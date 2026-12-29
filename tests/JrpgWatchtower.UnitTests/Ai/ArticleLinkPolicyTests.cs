using System.Diagnostics;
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
    [InlineData("[Square Enix](https://publisher.example/news_(jp)?id=1)'s post")]
    [InlineData("[Square Enix](https://publisher.example/news_(jp)?id=1)’s post")]
    [InlineData("“See [this](https://publisher.example/news_(jp)?id=1)” they said")]
    [InlineData("a [Kyoto](https://publisher.example/news_(jp)?id=1)-based studio")]
    [InlineData("[This](https://publisher.example/news_(jp)?id=1)—finally")]
    [InlineData("> - [Quoted](https://publisher.example/news_(jp)?id=1)'s\n>   [again](<https://publisher.example/news_(jp)?id=1>)'s")]
    [InlineData("[Publisher.example](https://publisher.example/news_(jp)?id=1) confirmed it")]
    [InlineData("[It](https://publisher.example/news_(jp)?id=1) follows Final Fantasy VII.The port uses Node.js, not Node.js/Deno.")]
    [InlineData("[Dr.Mario/Kirby](https://publisher.example/news_(jp)?id=1) v1.02/1.03, e.g. S.T.A.L.K.E.R. and .NET, by @studio")]
    [InlineData("[It](https://publisher.example/news_(jp)?id=1)は発売決定。任天堂/ソニーで発売。詳細は後日。")]
    [InlineData("[It](https://publisher.example/news_(jp)?id=1) is out in version 1.2.3.4, but wait...what/how?")]
    [InlineData("[It](https://publisher.example/news_(jp)?id=1) is announced.It is out.In stores, and/or `save.dat`")]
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
    [InlineData("[https://evil.example/](https://publisher.example/news_(jp)?id=1)")]
    [InlineData("[x](https://publisher.example/news_(jp)?id=1 \"https://evil.example/\")")]
    [InlineData("[x](https://publisher.example/news_(jp)?id=1)https://evil.example/")]
    [InlineData("[x](https://publisher.example/news_(jp)?id=1)'s https://evil.example/")]
    [InlineData("![https://evil.example/](https://publisher.example/news_(jp)?id=1)")]
    [InlineData("`[x](https://evil.example/)`")]
    [InlineData("    https://evil.example/")]
    [InlineData("`ftp://evil.example`")]
    [InlineData("`www.evil.example`")]
    [InlineData("```\nwww.evil.example\n```")]
    [InlineData("`https://publisher.example/news_(jp)?id=1`")]
    [InlineData("https\\://evil.example/x")]
    [InlineData("https&#58;//evil.example/x")]
    [InlineData("https://e**vil**.example/x")]
    [InlineData("a@evil.example")]
    [InlineData("`a@evil.example`")]
    [InlineData("evil.example/login")]
    [InlineData("evil.example:8080/login")]
    [InlineData("Go to evil.com.")]
    [InlineData("evil.c**om**")]
    [InlineData("evil.com.Then")]
    [InlineData("..evil.com")]
    [InlineData("wait...evil.com")]
    [InlineData("evil.example./login")]
    [InlineData("192.0.2.1/login")]
    [InlineData("192.0.2.1:8080/login")]
    [InlineData("xn--evil-xqa.example")]
    [InlineData("evil.xn--p1ai")]
    [InlineData("evil。com")]
    [InlineData("evil．example/login")]
    [InlineData("evil｡com")]
    [InlineData("evil\\.com")]
    [InlineData("shop.evil.co.jp")]
    [InlineData("publisher.example/other")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("text <b onclick=\"x\">bold</b>")]
    [InlineData("<!-- comment -->")]
    public void RejectsOtherLinksAndHtml(string addition)
    {
        var body = $"[Source](<{Url}>)\n\n{addition}";

        Assert.Throws<ArticleLinkException>(
            () => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(Article(body), [Source]));
    }

    [Theory]
    [InlineData("No link at all.")]
    [InlineData("![only an image](<https://publisher.example/news_(jp)?id=1>)")]
    public void RequiresALinkToAVerifiedSource(string body)
    {
        Assert.Throws<ArticleLinkException>(
            () => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(Article(body), [Source]));
    }

    [Fact]
    public void ChecksTitleAndSubtitleToo()
    {
        var article = Article($"[Source](<{Url}>)");

        Assert.Throws<ArticleLinkException>(() => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(
            article with { Title = "<b>Title</b>" }, [Source]));
        Assert.Throws<ArticleLinkException>(() => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(
            article with { Subtitle = "https://evil.example/" }, [Source]));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("a.")]
    [InlineData("a-")]
    [InlineData("a@")]
    [InlineData("あ。")]
    public void LongUnbrokenTextIsCheckedQuickly(string unit)
    {
        var text = string.Concat(Enumerable.Repeat(unit, 50_000 / unit.Length));
        var stopwatch = Stopwatch.StartNew();

        ArticleLinkPolicy.EnsureOnlyVerifiedLinks(Article($"[Source](<{Url}>)\n\n{text}"), [Source]);

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"Took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void LongUrlWithTrailingPunctuationIsRejectedQuickly()
    {
        var stopwatch = Stopwatch.StartNew();

        Assert.Throws<ArticleLinkException>(() => ArticleLinkPolicy.EnsureOnlyVerifiedLinks(
            Article($"[Source](<{Url}>)\n\n\\https://evil.example/{new string(')', 50_000)}"), [Source]));

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"Took {stopwatch.Elapsed}.");
    }

    private static ArticleWritingResponse Article(string body) => new("Title", null, body, "stub");
}
