using System.IO.Compression;
using System.Text;
using PartDrop.Services;
using Xunit;

namespace PartDrop.Tests;

public sealed class PptxExtractorValidationTests : IDisposable
{
    private readonly string _work = PptxTestFactory.CreateTempDirectory();

    public void Dispose()
    {
        if (Directory.Exists(_work))
        {
            Directory.Delete(_work, recursive: true);
        }
    }

    [Fact]
    public void Inspect_NullPath_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PptxExtractor.Inspect(null!));
    }

    [Fact]
    public void Inspect_EmptyPath_Throws()
    {
        Assert.Throws<ArgumentException>(() => PptxExtractor.Inspect(string.Empty));
    }

    [Fact]
    public void Inspect_MissingFile_ThrowsFileNotFound()
    {
        var path = Path.Combine(_work, "missing.pptx");
        Assert.Throws<FileNotFoundException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_WrongExtension_ThrowsInvalidData()
    {
        var path = PptxTestFactory.WriteValidPptx(_work, "deck.txt");
        Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_UppercaseExtension_Works()
    {
        var path = PptxTestFactory.WriteValidPptx(_work, "DECK.PPTX");
        var inspection = PptxExtractor.Inspect(path);
        Assert.Equal(1, inspection.SlideCount);
    }

    [Fact]
    public void Inspect_NonZipContent_ThrowsInvalidData()
    {
        var path = Path.Combine(_work, "fake.pptx");
        File.WriteAllText(path, "This is not a ZIP file.");
        Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_ZipWithoutPptxStructure_ThrowsInvalidData()
    {
        var path = PptxTestFactory.WriteRawZip(_work, "plain.pptx", archive =>
            PptxTestFactory.AddText(archive, "readme.txt", "hello"));
        Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_MissingContentTypes_ThrowsInvalidData()
    {
        var path = PptxTestFactory.WriteRawZip(_work, "broken.pptx", archive =>
            PptxTestFactory.AddText(archive, "ppt/presentation.xml", "<p:presentation />"));
        Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_MacroPart_ThrowsInvalidData()
    {
        var path = PptxTestFactory.WriteValidPptx(_work, "macro.pptx", archive =>
            PptxTestFactory.AddBytes(archive, "ppt/vbaProject.bin", new byte[] { 0x01, 0x02 }));
        Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_TooManyEntries_ThrowsInvalidData()
    {
        var path = PptxTestFactory.WriteRawZip(_work, "many.pptx", archive =>
        {
            for (var i = 0; i < 20_001; i++)
            {
                archive.CreateEntry($"part{i}.xml");
            }
        });
        Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_OversizedImage_ThrowsInvalidData()
    {
        // 101 MB of zeros compresses to a small file but reports its true length.
        var path = PptxTestFactory.WriteValidPptx(_work, "huge.pptx", archive =>
            PptxTestFactory.AddBytes(archive, "ppt/media/huge.png", new byte[101 * 1024 * 1024], CompressionLevel.Optimal));
        Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
    }

    [Fact]
    public void Inspect_ValidFile_MapsImagesToSlides()
    {
        var path = PptxTestFactory.WriteValidPptx(_work);
        var inspection = PptxExtractor.Inspect(path);
        Assert.Equal(1, inspection.SlideCount);
        var photo = Assert.Single(inspection.Images, image => image.FileName == "photo.png");
        Assert.Equal("Slide 1", photo.SlideSummary);
        var orphan = Assert.Single(inspection.Images, image => image.FileName == "orphan.svg");
        Assert.Equal("Not on a slide", orphan.SlideSummary);
    }

    [Fact]
    public void Inspect_TraversalRelationshipTarget_IsNotMapped()
    {
        var path = PptxTestFactory.WriteRawZip(_work, "traversal.pptx", archive =>
        {
            PptxTestFactory.AddText(archive, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\" />");
            PptxTestFactory.AddText(archive, "ppt/presentation.xml", "<p:presentation xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><p:sldIdLst><p:sldId id=\"256\" r:id=\"rId1\" /></p:sldIdLst></p:presentation>");
            PptxTestFactory.AddText(archive, "ppt/_rels/presentation.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide\" Target=\"slides/slide1.xml\" /></Relationships>");
            PptxTestFactory.AddText(archive, "ppt/slides/slide1.xml", "<p:sld xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" />");
            PptxTestFactory.AddText(archive, "ppt/slides/_rels/slide1.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rIdImage\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../../../ppt/media/photo.png\" /></Relationships>");
            PptxTestFactory.AddBytes(archive, "ppt/media/photo.png", PptxTestFactory.TinyPng);
        });
        var inspection = PptxExtractor.Inspect(path);
        var photo = Assert.Single(inspection.Images);
        Assert.Equal("Not on a slide", photo.SlideSummary);
    }

    [Fact]
    public void Inspect_MediaEntryWithTraversalSegment_IsSkipped()
    {
        var path = PptxTestFactory.WriteValidPptx(_work, "sneaky.pptx", archive =>
            PptxTestFactory.AddBytes(archive, "ppt/media/../evil.png", PptxTestFactory.TinyPng));
        var inspection = PptxExtractor.Inspect(path);
        Assert.DoesNotContain(inspection.Images, image => image.FileName == "evil.png");
    }

    [Fact]
    public void Export_DestinationEqualsSource_Throws()
    {
        var path = PptxTestFactory.WriteValidPptx(_work);
        var inspection = PptxExtractor.Inspect(path);
        var photo = Assert.Single(inspection.Images, image => image.FileName == "photo.png");
        Assert.Throws<InvalidOperationException>(() => PptxExtractor.ExportToFile(path, photo, path));
    }

    [Fact]
    public void Export_WritesExactBytes()
    {
        var path = PptxTestFactory.WriteValidPptx(_work);
        var inspection = PptxExtractor.Inspect(path);
        var photo = Assert.Single(inspection.Images, image => image.FileName == "photo.png");
        var destination = Path.Combine(_work, "out.png");
        PptxExtractor.ExportToFile(path, photo, destination);
        Assert.Equal(PptxTestFactory.TinyPng, File.ReadAllBytes(destination));
    }
}
