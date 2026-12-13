using PartDrop.Services;
using Xunit;

namespace PartDrop.Tests;

public sealed class FileNameSanitizationTests
{
    private static string SafeName(string fileName, string extension = ".png") =>
        new MediaImage($"ppt/media/{fileName}", fileName, extension, 10, Array.Empty<int>()).SafeFileName;

    [Fact]
    public void PlainName_IsUnchanged()
    {
        Assert.Equal("photo.png", SafeName("photo.png"));
    }

    [Fact]
    public void SpacesAndPunctuation_BecomeUnderscores()
    {
        Assert.Equal("my_photo_.png", SafeName("my photo!.png"));
    }

    [Theory]
    [InlineData("a<b.png", "a_b.png")]
    [InlineData("a>b.png", "a_b.png")]
    [InlineData("a:b.png", "a_b.png")]
    [InlineData("a\"b.png", "a_b.png")]
    [InlineData("a\\b.png", "a_b.png")]
    [InlineData("a|b.png", "a_b.png")]
    [InlineData("a?b.png", "a_b.png")]
    [InlineData("a*b.png", "a_b.png")]
    public void InvalidCharacters_BecomeUnderscores(string fileName, string expected)
    {
        Assert.Equal(expected, SafeName(fileName));
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("PRN")]
    [InlineData("AUX")]
    [InlineData("NUL")]
    [InlineData("COM1")]
    [InlineData("COM9")]
    [InlineData("LPT1")]
    [InlineData("LPT9")]
    public void ReservedNames_GetPrefix(string stem)
    {
        Assert.Equal($"_{stem}.png", SafeName($"{stem}.png"));
    }

    [Fact]
    public void ReservedNameCheck_IsCaseInsensitive()
    {
        Assert.Equal("_con.png", SafeName("con.png"));
    }

    [Theory]
    [InlineData("COM10")]
    [InlineData("CONSOLE")]
    [InlineData("NULL")]
    public void SimilarNames_AreNotReserved(string stem)
    {
        Assert.Equal($"{stem}.png", SafeName($"{stem}.png"));
    }

    [Fact]
    public void TrailingDots_AreTrimmed()
    {
        Assert.Equal("photo.png", SafeName("photo....png"));
    }

    [Fact]
    public void DotsOnlyName_FallsBackToImage()
    {
        Assert.Equal("image.png", SafeName("....png"));
    }

    [Fact]
    public void EmptyFileName_FallsBackToImage()
    {
        Assert.Equal("image.png", SafeName(string.Empty));
    }

    [Fact]
    public void SpacesOnlyName_BecomesUnderscores()
    {
        // Spaces are not kept characters, so each one becomes an underscore.
        Assert.Equal("___.png", SafeName("   "));
    }

    [Fact]
    public void LongName_IsTruncatedToEightyCharacters()
    {
        var stem = new string('a', 120);
        var result = SafeName($"{stem}.png");
        Assert.Equal(new string('a', 80) + ".png", result);
    }

    [Fact]
    public void UnicodeLetters_AreKept()
    {
        Assert.Equal("café.png", SafeName("café.png"));
        Assert.Equal("日本語.png", SafeName("日本語.png"));
    }

    [Fact]
    public void Extension_IsPreservedAsGiven()
    {
        var image = new MediaImage("ppt/media/photo.png", "photo.png", ".PNG", 10, Array.Empty<int>());
        Assert.Equal("photo.PNG", image.SafeFileName);
    }

    [Fact]
    public void DashesUnderscoresAndInnerDots_AreKept()
    {
        Assert.Equal("my-file_v2.final.png", SafeName("my-file_v2.final.png"));
    }
}
