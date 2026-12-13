using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace PartDrop.Services;

public sealed record PptxInspection(string FilePath, int SlideCount, IReadOnlyList<MediaImage> Images);

public sealed record MediaImage(string PartPath, string FileName, string Extension, long Length, IReadOnlyList<int> SlideNumbers)
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public string SlideSummary => SlideNumbers.Count == 0
        ? "Not on a slide"
        : string.Join(", ", SlideNumbers.Select(number => $"Slide {number}"));

    public string SafeFileName
    {
        get
        {
            var extensionIndex = FileName.LastIndexOf('.');
            var rawStem = extensionIndex > 0 ? FileName[..extensionIndex] : FileName;
            var safe = new string(rawStem.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' or '.' ? character : '_').Take(80).ToArray()).Trim('.', ' ');
            if (string.IsNullOrWhiteSpace(safe))
            {
                safe = "image";
            }

            if (ReservedNames.Contains(safe))
            {
                safe = "_" + safe;
            }

            return $"{safe}{Extension}";
        }
    }

    public string SizeLabel => Length switch
    {
        < 1024 => $"{Length} B",
        < 1024 * 1024 => $"{Length / 1024d:0.#} KB",
        _ => $"{Length / (1024d * 1024d):0.#} MB"
    };
}

public sealed record ExportResult(string FilePath, long Length, string Sha256);

public static class PptxExtractor
{
    private const int MaxArchiveEntries = 20_000;
    private const long MaxImageBytes = 100L * 1024 * 1024;
    private const long MaxTotalImageBytes = 1024L * 1024 * 1024;
    private const long MaxCompressionRatio = 100;
    private const long CompressionRatioGuardThresholdBytes = 10L * 1024 * 1024;
    private static readonly Regex SlidePartPattern = new(@"^ppt/slides/slide(?<index>\d+)\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".emf", ".wmf", ".svg"
    };

    public static PptxInspection Inspect(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        var file = new FileInfo(fullPath);
        if (!file.Exists)
        {
            throw new FileNotFoundException("The PowerPoint file was not found.", fullPath);
        }

        if (!string.Equals(file.Extension, ".pptx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("PartDrop reads .pptx files only.");
        }

        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
        if (archive.Entries.Count > MaxArchiveEntries)
        {
            throw new InvalidDataException("This presentation has too many package parts to inspect safely.");
        }

        foreach (var entry in archive.Entries)
        {
            EnsureEntryIsNotCompressionBomb(entry);
        }

        var entries = archive.Entries.ToDictionary(entry => entry.FullName, StringComparer.OrdinalIgnoreCase);
        if (entries.Keys.Any(name => name.StartsWith("ppt/vba", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("This presentation contains a macro part. PartDrop does not inspect macro-enabled files.");
        }

        if (!entries.ContainsKey("[Content_Types].xml") || !entries.ContainsKey("ppt/presentation.xml"))
        {
            throw new InvalidDataException("This is not a readable PowerPoint Open XML presentation.");
        }

        var media = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        long totalImageBytes = 0;
        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.StartsWith("ppt/media/", StringComparison.OrdinalIgnoreCase) ||
                !ImageExtensions.Contains(Path.GetExtension(entry.FullName)))
            {
                continue;
            }

            if (entry.FullName.Split('/').Contains(".."))
            {
                continue;
            }

            if (entry.Length > MaxImageBytes)
            {
                throw new InvalidDataException("An embedded image is larger than PartDrop's 100 MB safety limit.");
            }

            totalImageBytes += entry.Length;
            if (totalImageBytes > MaxTotalImageBytes)
            {
                throw new InvalidDataException("The presentation's embedded images exceed PartDrop's 1 GB inspection limit.");
            }

            media[entry.FullName] = entry;
        }

        var slides = GetSlides(archive, entries);
        var slideNumbersByImage = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (partPath, slideNumber) in slides)
        {
            var relsPath = GetRelationshipsPath(partPath);
            if (!entries.TryGetValue(relsPath, out var relsEntry))
            {
                continue;
            }

            foreach (var relationship in ReadRelationships(relsEntry))
            {
                if (string.Equals(relationship.TargetMode, "External", StringComparison.OrdinalIgnoreCase) ||
                    !relationship.Type.EndsWith("/image", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var resolved = ResolvePartPath(partPath, relationship.Target);
                if (resolved is null || !media.ContainsKey(resolved))
                {
                    continue;
                }

                if (!slideNumbersByImage.TryGetValue(resolved, out var slideNumbers))
                {
                    slideNumbers = new SortedSet<int>();
                    slideNumbersByImage.Add(resolved, slideNumbers);
                }

                slideNumbers.Add(slideNumber);
            }
        }

        var images = media.Values
            .OrderBy(entry => entry.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(entry => new MediaImage(
                entry.FullName,
                Path.GetFileName(entry.FullName),
                Path.GetExtension(entry.FullName).ToLowerInvariant(),
                entry.Length,
                slideNumbersByImage.TryGetValue(entry.FullName, out var slideNumbers)
                    ? slideNumbers.ToArray()
                    : Array.Empty<int>()))
            .ToArray();

        return new PptxInspection(fullPath, slides.Count, images);
    }

    public static ExportResult ExportToTemp(string sourcePath, MediaImage image)
    {
        var directory = Path.Combine(Path.GetTempPath(), "PartDrop");
        Directory.CreateDirectory(directory);
        var name = Path.GetFileNameWithoutExtension(image.SafeFileName);
        var destination = Path.Combine(directory, $"{name}-{Guid.NewGuid():N}{image.Extension}");
        return ExportVerified(sourcePath, image, destination);
    }

    public static ExportResult ExportToFile(string sourcePath, MediaImage image, string destinationPath)
    {
        return ExportVerified(sourcePath, image, Path.GetFullPath(destinationPath));
    }

    private static ExportResult ExportVerified(string sourcePath, MediaImage image, string destinationPath)
    {
        var fullSourcePath = Path.GetFullPath(sourcePath);
        if (string.Equals(fullSourcePath, Path.GetFullPath(destinationPath), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Choose a different destination. PartDrop will not overwrite the presentation.");
        }

        var bytes = ReadImageBytes(fullSourcePath, image);
        var sourceHash = Convert.ToHexString(SHA256.HashData(bytes));
        var destinationDirectory = Path.GetDirectoryName(destinationPath);
        if (string.IsNullOrEmpty(destinationDirectory))
        {
            throw new IOException("Choose a valid destination folder.");
        }

        Directory.CreateDirectory(destinationDirectory);
        var tempPath = Path.Combine(destinationDirectory, $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.part");
        try
        {
            using (var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(bytes);
                output.Flush(flushToDisk: true);
            }

            using (var verify = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var outputHash = Convert.ToHexString(SHA256.HashData(verify));
                if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(sourceHash), Encoding.ASCII.GetBytes(outputHash)))
                {
                    throw new IOException("The extracted image did not pass SHA-256 verification.");
                }
            }

            File.Move(tempPath, destinationPath, overwrite: true);
            return new ExportResult(destinationPath, bytes.LongLength, sourceHash);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static byte[] ReadImageBytes(string sourcePath, MediaImage image)
    {
        using var file = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: false);
        var entry = archive.GetEntry(image.PartPath);
        if (entry is null || entry.Length != image.Length || entry.Length > MaxImageBytes || entry.Length > int.MaxValue)
        {
            throw new InvalidDataException("The embedded image changed or is no longer available. Inspect the presentation again.");
        }

        EnsureEntryIsNotCompressionBomb(entry);

        using var source = entry.Open();
        using var buffer = new MemoryStream((int)entry.Length);
        source.CopyTo(buffer);
        if (buffer.Length != entry.Length)
        {
            throw new InvalidDataException("The embedded image was incomplete. Inspect the presentation again.");
        }

        return buffer.ToArray();
    }

    private static void EnsureEntryIsNotCompressionBomb(ZipArchiveEntry entry)
    {
        if (entry.Length <= CompressionRatioGuardThresholdBytes || entry.CompressedLength <= 0)
        {
            return;
        }

        if (entry.Length / (double)entry.CompressedLength > MaxCompressionRatio)
        {
            throw new InvalidDataException("A package part expands far beyond its stored size. PartDrop stopped for safety.");
        }
    }

    private static List<(string PartPath, int Number)> GetSlides(ZipArchive archive, Dictionary<string, ZipArchiveEntry> entries)
    {
        var fallback = entries.Keys
            .Select(path => (Path: path, Match: SlidePartPattern.Match(path)))
            .Where(item => item.Match.Success)
            .Select(item =>
            {
                var parsed = int.TryParse(item.Match.Groups["index"].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index);
                return (item.Path, Parsed: parsed, Index: index);
            })
            .Where(item => item.Parsed)
            .Select(item => (PartPath: item.Path, item.Index))
            .OrderBy(item => item.Index)
            .ToArray();

        if (!entries.TryGetValue("ppt/presentation.xml", out var presentationEntry) ||
            !entries.TryGetValue("ppt/_rels/presentation.xml.rels", out var presentationRelsEntry))
        {
            return fallback.Select((item, index) => (item.PartPath, index + 1)).ToList();
        }

        var targetsById = ReadRelationships(presentationRelsEntry)
            .Where(item => item.Type.EndsWith("/slide", StringComparison.OrdinalIgnoreCase) &&
                           !string.Equals(item.TargetMode, "External", StringComparison.OrdinalIgnoreCase))
            .Select(item => (item.Id, PartPath: ResolvePartPath("ppt/presentation.xml", item.Target)))
            .Where(item => item.PartPath is not null)
            .ToDictionary(item => item.Id, item => item.PartPath!, StringComparer.Ordinal);

        var orderedIds = LoadXml(presentationEntry).Descendants()
            .Where(element => element.Name.LocalName == "sldId")
            .Select(element => element.Attribute(XName.Get("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships"))?.Value)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToArray();

        var ordered = orderedIds
            .Where(id => targetsById.ContainsKey(id!))
            .Select(id => targetsById[id!])
            .Where(path => entries.ContainsKey(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select((path, index) => (PartPath: path, Number: index + 1))
            .ToList();

        return ordered.Count > 0
            ? ordered
            : fallback.Select((item, index) => (item.PartPath, index + 1)).ToList();
    }

    private static string GetRelationshipsPath(string partPath)
    {
        var separator = partPath.LastIndexOf('/');
        return $"{partPath[..separator]}/_rels/{partPath[(separator + 1)..]}.rels";
    }

    private static Relationship[] ReadRelationships(ZipArchiveEntry entry)
    {
        return LoadXml(entry).Descendants()
            .Where(element => element.Name.LocalName == "Relationship")
            .Select(element => new Relationship(
                (string?)element.Attribute("Id") ?? string.Empty,
                (string?)element.Attribute("Type") ?? string.Empty,
                (string?)element.Attribute("Target") ?? string.Empty,
                (string?)element.Attribute("TargetMode") ?? string.Empty))
            .Where(item => item.Id.Length > 0 && item.Type.Length > 0 && item.Target.Length > 0)
            .ToArray();
    }

    private static string? ResolvePartPath(string sourcePartPath, string target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Contains(':'))
        {
            return null;
        }

        string decoded;
        try
        {
            decoded = Uri.UnescapeDataString(target.Replace('\\', '/'));
        }
        catch (UriFormatException)
        {
            return null;
        }

        var segments = decoded.StartsWith('/')
            ? new List<string>()
            : sourcePartPath[..sourcePartPath.LastIndexOf('/')].Split('/').ToList();

        foreach (var segment in decoded.TrimStart('/').Split('/'))
        {
            if (segment is "" or ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count == 0)
                {
                    return null;
                }

                segments.RemoveAt(segments.Count - 1);
                continue;
            }

            segments.Add(segment);
        }

        var result = string.Join("/", segments);
        return result.StartsWith("ppt/media/", StringComparison.OrdinalIgnoreCase) ? result : null;
    }

    private static XDocument LoadXml(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 16 * 1024 * 1024,
            MaxCharactersFromEntities = 0,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true
        });
        return XDocument.Load(reader, LoadOptions.None);
    }

    private sealed record Relationship(string Id, string Type, string Target, string TargetMode);
}
