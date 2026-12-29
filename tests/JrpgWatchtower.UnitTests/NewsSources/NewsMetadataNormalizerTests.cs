using JrpgWatchtower.Infrastructure.NewsSources;

namespace JrpgWatchtower.UnitTests.NewsSources;

public class NewsMetadataNormalizerTests
{
    [Theory]
    [InlineData("https://example.com/story?utm_source=rss#section", "https://example.com/story")]
    [InlineData("HTTPS://Example.COM/story/", "https://example.com/story")]
    [InlineData("https://example.com/story?b=2&a=1", "https://example.com/story?a=1&b=2")]
    public void NormalizeUrl_RemovesTrackingFragmentAndCanonicalizes(string input, string expected)
    {
        Assert.Equal(expected, NewsMetadataNormalizer.NormalizeUrl(input));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("ftp://example.com/story")]
    [InlineData("/story")]
    public void NormalizeUrl_RejectsAnythingButHttp(string input)
    {
        Assert.Throws<ArgumentException>(() => NewsMetadataNormalizer.NormalizeUrl(input));
    }

    [Fact]
    public void ComputeContentHash_IsStableForEquivalentWhitespace()
    {
        var first = NewsMetadataNormalizer.ComputeContentHash(
            "  New   JRPG announced ",
            "Details  are confirmed.",
            "https://example.com/story");
        var second = NewsMetadataNormalizer.ComputeContentHash(
            "New JRPG announced",
            "Details are confirmed.",
            "https://example.com/story");

        Assert.Equal(first, second);
        Assert.Equal(64, first.Length);
    }

    [Fact]
    public void ComputeContentHash_ChangesWhenTitleChanges()
    {
        var first = NewsMetadataNormalizer.ComputeContentHash(
            "Announcement",
            null,
            "https://example.com/story");
        var second = NewsMetadataNormalizer.ComputeContentHash(
            "Different announcement",
            null,
            "https://example.com/story");

        Assert.NotEqual(first, second);
    }
}
