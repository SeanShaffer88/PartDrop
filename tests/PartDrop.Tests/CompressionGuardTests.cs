using System.IO.Compression;
using PartDrop.Services;
using Xunit;

namespace PartDrop.Tests;

public sealed class CompressionGuardTests : IDisposable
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
    public void Inspect_HighlyCompressibleLargeEntry_ThrowsInvalidData()
    {
        // 20 MB of zeros: under the 100 MB image cap, but the stored size is tiny.
        var path = PptxTestFactory.WriteValidPptx(_work, "bomb.pptx", archive =>
            PptxTestFactory.AddBytes(archive, "ppt/media/bomb.png", new byte[20 * 1024 * 1024], CompressionLevel.Optimal));
        var error = Assert.Throws<InvalidDataException>(() => PptxExtractor.Inspect(path));
        Assert.Contains("expands far beyond", error.Message);
    }

    [Fact]
    public void Inspect_HighlyCompressibleSmallEntry_Works()
    {
        // 1 MB of zeros has a high ratio but stays under the size threshold.
        var path = PptxTestFactory.WriteValidPptx(_work, "small.pptx", archive =>
            PptxTestFactory.AddBytes(archive, "ppt/media/small.png", new byte[1024 * 1024], CompressionLevel.Optimal));
        var inspection = PptxExtractor.Inspect(path);
        Assert.Contains(inspection.Images, image => image.FileName == "small.png");
    }

    [Fact]
    public void Inspect_LargeIncompressibleEntry_Works()
    {
        // Over the size threshold but with a ratio near 1:1, so the guard passes.
        var bytes = new byte[11 * 1024 * 1024];
        new Random(1234).NextBytes(bytes);
        var path = PptxTestFactory.WriteValidPptx(_work, "dense.pptx", archive =>
            PptxTestFactory.AddBytes(archive, "ppt/media/dense.png", bytes, CompressionLevel.Optimal));
        var inspection = PptxExtractor.Inspect(path);
        Assert.Contains(inspection.Images, image => image.FileName == "dense.png");
    }
}
