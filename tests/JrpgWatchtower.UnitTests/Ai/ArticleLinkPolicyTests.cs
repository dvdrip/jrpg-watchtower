using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Services;

namespace JrpgWatchtower.UnitTests.Ai;

public class ArticleLinkPolicyTests
{
    private const string Url = "https://publisher.example/news_(jp)?id=1";
    private static readonly ResearchSourceDto Source = new(Url, "Announcement", null);

    [Theory]
    [InlineData("[Source](<https://publisher.example/news_(jp)?id=1>)")]
    [InlineData("[Source](https://publisher.example/news_(jp)?id=1&utm_source=x \"Title\").")]
    [InlineData("[Source][1]\n\n[1]: https://publisher.example/news_(jp)?id=1")]
    [InlineData("Read <https://publisher.example/news_(jp)?id=1>.")]
    [InlineData("Read (https://publisher.example/news_(jp)?id=1).")]
    [InlineData("**https://publisher.example/news_(jp)?id=1** and I <3 it")]
    public void AllowsVerifiedSources(string body)
    {
        ArticleLinkPolicy.EnsureOnlyVerifiedLinks(Article(body), [Source]);
    }

    [Theory]
    [InlineData("[x](https://evil.example/)")]
    [InlineData("[x](https://publisher.example/news_(jp)?id=2)")]
    [InlineData("[x](https://publisher.example@evil.example/news)")]
    [InlineData("[x](//evil.example/)")]
    [InlineData("[x](/relative)")]
    [InlineData("[x](javascript:alert(1))")]
    [InlineData("[x](mailto:a@evil.example)")]
    [InlineData("[x][1]\n\n[1]: https://evil.example/")]
    [InlineData("[1]: https://evil.example/unused")]
    [InlineData("<https://evil.example/>")]
    [InlineData("<a@evil.example>")]
    [InlineData("https://evil.example/")]
    [InlineData("HTTPS://evil.example/")]
    [InlineData("www.evil.example")]
    [InlineData("`https://evil.example/`")]
    [InlineData("![x](https://evil.example/x.png)")]
    [InlineData("![x][1]\n\n[1]: https://evil.example/x.png")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("text <b onclick=\"x\">bold</b>")]
    [InlineData("<!-- comment -->")]
    public void RejectsOtherLinksAndHtml(string addition)
    {
        var body = $"[Source](<{Url}>)\n\n{addition}";

        Assert.Throws<InvalidOperationException>(
            () => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(Article(body), [Source]));
    }

    [Theory]
    [InlineData("No link at all.")]
    [InlineData("![only an image](<https://publisher.example/news_(jp)?id=1>)")]
    public void RequiresALinkToAVerifiedSource(string body)
    {
        Assert.Throws<InvalidOperationException>(
            () => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(Article(body), [Source]));
    }

    [Fact]
    public void ChecksTitleAndSubtitleToo()
    {
        var article = Article($"[Source](<{Url}>)");

        Assert.Throws<InvalidOperationException>(() => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(
            article with { Title = "<b>Title</b>" }, [Source]));
        Assert.Throws<InvalidOperationException>(() => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(
            article with { Subtitle = "https://evil.example/" }, [Source]));
    }

    private static ArticleWritingResponse Article(string body) => new("Title", null, body, "stub");
}
