using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Infrastructure.Publishing;
using Microsoft.Playwright;

namespace JrpgWatchtower.UnitTests.Publishing;

// Every request is answered from this file; nothing reaches the network.
public sealed class SubstackEditorAutomationTests : IAsyncLifetime
{
    private const string EditorUrl = "https://publication.test/publish/post";
    private const string PostUrl = "https://publication.test/p/new-game";
    private const string PostPage = "<h1>New game</h1>";
    private static readonly PublishingRequest Request = new(Guid.NewGuid(), "New game", "Subtitle", "Body");

    private readonly Dictionary<string, string> pages = new();
    private IPlaywright? playwright;
    private IBrowser? browser;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (browser is not null)
        {
            await browser.DisposeAsync();
        }

        playwright?.Dispose();
    }

    [BrowserFact]
    public async Task WaitsForTheEditorAndConfirms()
    {
        pages[EditorUrl] = Editor($"location.href = '{PostUrl}?utm=x'", renderDelay: 1000);
        pages[PostUrl] = PostPage;

        Assert.Equal(PostUrl, await PublishAsync());
    }

    [BrowserFact]
    public async Task FindsThePostThroughANewLinkWithTheRightTitle()
    {
        pages[EditorUrl] = Editor(
            """
            document.body.innerHTML = '<a href="/p/other-post">x</a><a href="/p/new-game">y</a>';
            history.pushState({}, '', '/publish/posts/detail/1/share-center');
            """);
        pages["https://publication.test/p/other-post"] = "<h1>Other post</h1>";
        pages[PostUrl] = PostPage;

        Assert.Equal(PostUrl, await PublishAsync());
    }

    [BrowserFact]
    public async Task StayingInTheEditorAfterTheFinalClickIsNotSuccess()
    {
        pages[EditorUrl] = Editor("history.pushState({}, '', '/publish/post/123')");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(PublishAsync);

        Assert.Contains("/publish/post/123", exception.Message);
    }

    [BrowserFact]
    public async Task MissingEditorIsReportedAsNotPublished()
    {
        pages[EditorUrl] = "<h1>Sign in</h1>";

        await Assert.ThrowsAsync<ArticleNotPublishedException>(PublishAsync);
    }

    [BrowserFact]
    public async Task MissingFinalButtonIsReportedAsNotPublished()
    {
        pages[EditorUrl] = Editor("").Replace("Send to everyone now", "Something else");

        await Assert.ThrowsAsync<ArticleNotPublishedException>(PublishAsync);
    }

    private static string Editor(string onPublish, int renderDelay = 0) =>
        $$"""
        <body><script>
        setTimeout(() => {
          document.body.innerHTML =
            '<textarea placeholder="Title"></textarea><div contenteditable="true"></div><button id="next">Continue</button>';
          document.getElementById('next').onclick = () => setTimeout(() => {
            const button = document.createElement('button');
            button.textContent = 'Send to everyone now';
            button.onclick = () => { {{onPublish}} };
            document.body.append(button);
          }, 300);
        }, {{renderDelay}});
        </script></body>
        """;

    private async Task<string> PublishAsync()
    {
        playwright = await Playwright.CreateAsync();
        browser = await playwright.Chromium.LaunchAsync(new() { Channel = BrowserFactAttribute.Channel });
        var context = await browser.NewContextAsync();
        await context.RouteAsync("**/*", route =>
        {
            var url = route.Request.Url.Split('?')[0];
            return route.FulfillAsync(pages.TryGetValue(url, out var html)
                ? new() { ContentType = "text/html", Body = html }
                : new() { Status = 404 });
        });
        var page = await context.NewPageAsync();
        return await SubstackEditorAutomation.PublishAsync(
            page, EditorUrl, Request, TimeSpan.FromSeconds(4), CancellationToken.None);
    }
}
