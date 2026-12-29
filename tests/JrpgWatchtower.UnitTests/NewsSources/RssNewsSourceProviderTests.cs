using System.Net;
using JrpgWatchtower.Infrastructure.NewsSources;
using Microsoft.Extensions.Logging.Abstractions;

namespace JrpgWatchtower.UnitTests.NewsSources;

public class RssNewsSourceProviderTests
{
    private const string Feed =
        """
        <rss version="2.0"><channel><title>t</title><link>https://a.test</link><description>d</description>
        <item><title>News</title><link>https://a.test/news</link></item></channel></rss>
        """;

    [Fact]
    public async Task RetrieveAsync_RetriesATimeout()
    {
        var handler = new StubHandler(attempt => attempt == 1
            ? throw new TaskCanceledException("timeout")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Feed) });

        var items = await RetrieveAsync(handler, CancellationToken.None);

        Assert.Single(items);
        Assert.Equal(2, handler.Attempts);
    }

    [Fact]
    public async Task RetrieveAsync_ThrowsTheTimeoutOfTheLastAttempt()
    {
        var handler = new StubHandler(_ => throw new TaskCanceledException("timeout"));

        var exception = await Assert.ThrowsAsync<TaskCanceledException>(
            () => RetrieveAsync(handler, CancellationToken.None));

        Assert.Equal("timeout", exception.Message);
        Assert.Equal(3, handler.Attempts);
    }

    [Fact]
    public async Task RetrieveAsync_DoesNotTreatCallerCancellationAsATimeout()
    {
        using var cancellation = new CancellationTokenSource();
        var handler = new StubHandler(_ =>
        {
            cancellation.Cancel();
            throw new TaskCanceledException("stopped by caller");
        });

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => RetrieveAsync(handler, cancellation.Token));

        Assert.Equal("stopped by caller", exception.Message);
        Assert.Equal(1, handler.Attempts);
    }

    [Fact]
    public async Task RetrieveAsync_KeepsAnItemWithAnUnreadableDate()
    {
        var feed = Feed.Replace(
            "</item>",
            """
            <pubDate>sometime soon</pubDate></item>
            <item><title>Dated</title><link>https://a.test/dated</link>
            <pubDate>Tue, 01 Dec 2026 10:00:00 GMT</pubDate></item>
            """);
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(feed)
        });

        var items = await RetrieveAsync(handler, CancellationToken.None);

        Assert.Collection(
            items,
            item => Assert.Null(item.PublishedAt),
            item => Assert.Equal(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), item.PublishedAt));
    }

    [Fact]
    public async Task RetrieveAsync_TurnsAnHtmlDescriptionIntoText()
    {
        var feed = Feed.Replace(
            "</item>",
            "<description><![CDATA[<img src=\"https://a.test/a.jpg\"> Tom &amp; Jerry&#8217;s RPG &lt;3 &hellip;]]></description></item>");

        Assert.Equal("Tom & Jerry\u2019s RPG <3 \u2026", await RetrieveDescriptionAsync(feed));
    }

    [Theory]
    [InlineData("", "From content")]
    [InlineData("<summary>From summary</summary>", "From summary")]
    public async Task RetrieveAsync_UsesAtomContentWhenThereIsNoSummary(string summary, string expected)
    {
        var feed =
            $"""
            <feed xmlns="http://www.w3.org/2005/Atom"><title>t</title><id>f</id><updated>2026-12-01T10:00:00Z</updated>
            <entry><title>News</title><id>1</id><updated>2026-12-01T10:00:00Z</updated>
            <link rel="alternate" href="https://a.test/news"/>{summary}
            <content type="html">&lt;p&gt;From content&lt;/p&gt;</content></entry></feed>
            """;

        Assert.Equal(expected, await RetrieveDescriptionAsync(feed));
    }

    [Theory]
    [InlineData("<link rel=\"self\" href=\"https://a.test/entry.xml\"/><link href=\"https://a.test/news\"/>", "https://a.test/news")]
    [InlineData("<link href=\"/news\"/>", "https://a.test/news")]
    [InlineData("<link xml:base=\"https://b.test/blog/\" href=\"news\"/>", "https://b.test/blog/news")]
    [InlineData("<link xml:base=\"/blog/\" href=\"news\"/>", "https://a.test/blog/news")]
    [InlineData("<link href=\"//b.test/news\"/>", "https://b.test/news")]
    [InlineData("<link/>", "tag:a.test,2026:1")]
    [InlineData("<link href=\"\"/>", "tag:a.test,2026:1")]
    [InlineData("<link href=\"//\"/>", "tag:a.test,2026:1")]
    public async Task RetrieveAsync_ReadsAtomLinksWithoutRel(string links, string expected)
    {
        var feed =
            $"""
            <feed xmlns="http://www.w3.org/2005/Atom"><title>t</title><id>f</id><updated>2026-12-01T10:00:00Z</updated>
            <entry><title>News</title><id>tag:a.test,2026:1</id><updated>2026-12-01T10:00:00Z</updated>
            {links}</entry></feed>
            """;
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(feed)
        });

        var item = Assert.Single(await RetrieveAsync(handler, CancellationToken.None));

        Assert.Equal(expected, item.SourceUrl);
    }

    [Theory]
    [InlineData("<link>https://a.test/news</link><guid>abc123</guid>", "https://a.test/news")]
    [InlineData("<link>/news</link><guid>abc123</guid>", "https://a.test/news")]
    [InlineData("<link></link><guid isPermaLink=\"false\">abc123</guid>", "abc123")]
    [InlineData("<guid>abc123</guid>", "abc123")]
    [InlineData("<guid>https://a.test/news</guid>", "https://a.test/news")]
    public async Task RetrieveAsync_ReadsRssLinks(string elements, string expected)
    {
        var feed = $"<rss version=\"2.0\"><channel><title>t</title><item><title>News</title>{elements}</item></channel></rss>";
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(feed)
        });

        var item = Assert.Single(await RetrieveAsync(handler, CancellationToken.None));

        Assert.Equal(expected, item.SourceUrl);
    }

    private static async Task<string?> RetrieveDescriptionAsync(string feed)
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(feed)
        });

        return Assert.Single(await RetrieveAsync(handler, CancellationToken.None)).Description;
    }

    private static Task<IReadOnlyCollection<Application.DTOs.DiscoveredNewsDto>> RetrieveAsync(
        StubHandler handler,
        CancellationToken cancellationToken) =>
        new RssNewsSourceProvider(new StubClientFactory(handler), NullLogger<RssNewsSourceProvider>.Instance)
            .RetrieveAsync(Guid.NewGuid(), "https://a.test/feed", cancellationToken);

    private sealed class StubClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class StubHandler(Func<int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Yield();
            return respond(++Attempts);
        }
    }
}
