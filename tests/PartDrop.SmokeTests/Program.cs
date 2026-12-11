using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using PartDrop.Services;

var work = Path.Combine(Path.GetTempPath(), $"PartDrop-Smoke-{Guid.NewGuid():N}");
Directory.CreateDirectory(work);
string? dragOutput = null;
try
{
    var source = Path.Combine(work, "sample.pptx");
    var expectedBytes = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0x01, 0x02, 0x03 };
    WriteSample(source, expectedBytes, includeMacro: false);
    var originalHash = HashFile(source);

    var inspection = PptxExtractor.Inspect(source);
    Check(inspection.SlideCount == 1, "one slide is detected");
    Check(inspection.Images.Count == 2, "embedded images are listed; external targets are not fetched");
    var photo = inspection.Images.Single(image => image.FileName == "photo.png");
    Check(photo.SlideSummary == "Slide 1", "image is mapped to its slide");
    var orphan = inspection.Images.Single(image => image.FileName == "orphan.svg");
    Check(orphan.SlideSummary == "Not on a slide", "unreferenced media is shown without a slide");
    Check(HashFile(source) == originalHash, "inspection leaves the source unchanged");

    var savedPath = Path.Combine(work, "saved-photo.png");
    var export = PptxExtractor.ExportToFile(source, photo, savedPath);
    Check(File.ReadAllBytes(savedPath).SequenceEqual(expectedBytes), "saved output matches the embedded bytes");
    Check(export.Sha256 == Convert.ToHexString(SHA256.HashData(expectedBytes)), "SHA-256 matches the embedded bytes");
    Check(HashFile(source) == originalHash, "export leaves the source unchanged");

    var drag = PptxExtractor.ExportToTemp(source, photo);
    dragOutput = drag.FilePath;
    Check(File.ReadAllBytes(drag.FilePath).SequenceEqual(expectedBytes), "drag payload matches the embedded bytes");
    Check(HashFile(source) == originalHash, "drag payload creation leaves the source unchanged");

    var macroFile = Path.Combine(work, "macro-part.pptx");
    WriteSample(macroFile, expectedBytes, includeMacro: true);
    AssertThrows<InvalidDataException>(() => PptxExtractor.Inspect(macroFile), "macro parts are rejected");

    Console.WriteLine("PASS: slide mapping, unreferenced media, external-target handling, byte-exact save and drag payloads, SHA-256, source immutability, and macro rejection.");
}
finally
{
    if (dragOutput is not null && File.Exists(dragOutput))
    {
        File.Delete(dragOutput);
    }

    if (Directory.Exists(work))
    {
        Directory.Delete(work, recursive: true);
    }
}

static void WriteSample(string path, byte[] imageBytes, bool includeMacro)
{
    using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
    using var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: false);
    AddText(archive, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\" />");
    AddText(archive, "ppt/presentation.xml", "<p:presentation xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><p:sldIdLst><p:sldId id=\"256\" r:id=\"rId1\" /></p:sldIdLst></p:presentation>");
    AddText(archive, "ppt/_rels/presentation.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide\" Target=\"slides/slide1.xml\" /></Relationships>");
    AddText(archive, "ppt/slides/slide1.xml", "<p:sld xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" />");
    AddText(archive, "ppt/slides/_rels/slide1.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rIdImage\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/photo.png\" /><Relationship Id=\"rIdExternal\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"https://127.0.0.1:9/linked.png\" TargetMode=\"External\" /></Relationships>");
    AddBytes(archive, "ppt/media/photo.png", imageBytes);
    AddText(archive, "ppt/media/orphan.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" />");
    if (includeMacro)
    {
        AddBytes(archive, "ppt/vbaProject.bin", new byte[] { 0x01, 0x02, 0x03 });
    }
}

static void AddText(ZipArchive archive, string name, string content)
{
    var entry = archive.CreateEntry(name, CompressionLevel.NoCompression);
    using var stream = entry.Open();
    var bytes = Encoding.UTF8.GetBytes(content);
    stream.Write(bytes, 0, bytes.Length);
}

static void AddBytes(ZipArchive archive, string name, byte[] content)
{
    var entry = archive.CreateEntry(name, CompressionLevel.NoCompression);
    using var stream = entry.Open();
    stream.Write(content, 0, content.Length);
}

static string HashFile(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

static void Check(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException($"Regression check failed: {description}");
    }
}

static void AssertThrows<TException>(Action action, string description) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        Console.WriteLine($"PASS: {description}.");
        return;
    }

    throw new InvalidOperationException($"Regression check failed: {description}");
}
