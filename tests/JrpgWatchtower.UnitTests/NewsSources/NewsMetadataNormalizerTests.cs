using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Infrastructure.NewsSources;

namespace JrpgWatchtower.UnitTests.NewsSources;

public class NewsMetadataNormalizerTests
{
    [Theory]
    [InlineData("https://example.com/story?utm_source=rss#section", "https://example.com/story")]
    [InlineData("HTTPS://Example.COM/story/", "https://example.com/story")]
    [InlineData("https://example.com/story?b=2&a=1", "https://example.com/story?a=1&b=2")]
    [InlineData("https://[2001:DB8::1]:8443/story", "https://[2001:db8::1]:8443/story")]
    public void NormalizeUrl_RemovesTrackingFragmentAndCanonicalizes(string input, string expected)
    {
        Assert.Equal(expected, NewsMetadataNormalizer.NormalizeUrl(input));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("ftp://example.com/story")]
    [InlineData("https://a\u200D.example/news")]
    [InlineData("https://a\uFFFD.example/news")]
    [InlineData("/story")]
    public void NormalizeUrl_RejectsAnythingButHttp(string input)
    {
        Assert.Throws<ArgumentException>(() => NewsMetadataNormalizer.NormalizeUrl(input));
    }

    [Theory]
    [InlineData("https://videos.example/@Studio/post/1", "https://videos.example/@Studio", true)]
    [InlineData("https://videos.example/@Studio", "https://videos.example/@Studio/", true)]
    [InlineData("https://VIDEOS.example/%40Studio/1", "https://videos.example/@Studio", true)]
    [InlineData("https://videos.example/anything", "https://videos.example", true)]
    [InlineData("https://videos.example/anything", "https://videos.example/", true)]
    [InlineData("https://videos.example/@StudioFan", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@studio", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/watch?v=1", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@Studio/../@other", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@Studio/%2e%2e/@other", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@Studio/%2e%2e%2f@other", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@Studio%5c..%5c@other", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@Studio/%252e%252e%252f@other", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@Studio/%255C@other", "https://videos.example/@Studio", false)]
    [InlineData("https://[2001:db8::1]/@Studio/1", "https://[2001:db8::1]/@Studio", true)]
    [InlineData("https://[2001:db8::1]/@Studio/1", "https://[2001:db8::2]/@Studio", false)]
    [InlineData("https://other.example/@Studio", "https://videos.example/@Studio", false)]
    [InlineData("https://videos.example/@Studio", "not a url", false)]
    [InlineData("https://videos.example/@Studio", "https://a\u200D.example/", false)]
    public void IsWithinSite_ComparesHostAndPath(string url, string websiteUrl, bool expected)
    {
        Assert.Equal(expected, SourceUrl.IsWithinSite(url, websiteUrl));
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

    [Theory]
    [InlineData("New JRPG announced", LongDescription, true)]
    [InlineData("New JRPG announced", null, false)]
    [InlineData("New JRPG announced", "Read more on our site.", false)]
    [InlineData("(untitled)", LongDescription, false)]
    [InlineData(" ", LongDescription, false)]
    public void ComputeContentHash_IgnoresTheUrlOnlyForDistinctiveText(
        string title,
        string? description,
        bool expectSameHash)
    {
        var first = NewsMetadataNormalizer.ComputeContentHash(title, description, "https://a.test/story");
        var second = NewsMetadataNormalizer.ComputeContentHash(title, description, "https://b.test/other");

        Assert.Equal(expectSameHash, first == second);
    }

    private const string LongDescription =
        "The studio confirmed a new turn-based adventure for next spring, with a demo arriving in January.";
}
