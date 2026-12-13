using System.IO.Compression;
using System.Text;

namespace PartDrop.Tests;

/// <summary>Builds small .pptx packages on disk for extractor tests.</summary>
internal static class PptxTestFactory
{
    public static readonly byte[] TinyPng = { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0x01, 0x02, 0x03 };

    public static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"PartDrop-Tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>Writes a valid one-slide package. The slide uses photo.png. orphan.svg is not used.</summary>
    public static string WriteValidPptx(string directory, string fileName = "sample.pptx", Action<ZipArchive>? customize = null)
    {
        var path = Path.Combine(directory, fileName);
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: false);
        AddText(archive, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\" />");
        AddText(archive, "ppt/presentation.xml", "<p:presentation xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><p:sldIdLst><p:sldId id=\"256\" r:id=\"rId1\" /></p:sldIdLst></p:presentation>");
        AddText(archive, "ppt/_rels/presentation.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide\" Target=\"slides/slide1.xml\" /></Relationships>");
        AddText(archive, "ppt/slides/slide1.xml", "<p:sld xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" />");
        AddText(archive, "ppt/slides/_rels/slide1.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rIdImage\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/photo.png\" /></Relationships>");
        AddBytes(archive, "ppt/media/photo.png", TinyPng, CompressionLevel.NoCompression);
        AddText(archive, "ppt/media/orphan.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" />");
        customize?.Invoke(archive);
        return path;
    }

    public static string WriteRawZip(string directory, string fileName, Action<ZipArchive> build)
    {
        var path = Path.Combine(directory, fileName);
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: false);
        build(archive);
        return path;
    }

    public static void AddText(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.NoCompression);
        using var stream = entry.Open();
        var bytes = Encoding.UTF8.GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }

    public static void AddBytes(ZipArchive archive, string name, byte[] content, CompressionLevel level = CompressionLevel.NoCompression)
    {
        var entry = archive.CreateEntry(name, level);
        using var stream = entry.Open();
        stream.Write(content, 0, content.Length);
    }
}
