using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace JrpgWatchtower.Infrastructure.Publishing;

public sealed class SubstackPublishingService(
    IOptions<SubstackPublishingOptions> options) : IArticlePublishingService
{
    public async Task<PublishingResult> PublishAsync(
        PublishingRequest request,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.NewPostUrl))
        {
            throw new InvalidOperationException("Substack:NewPostUrl must be configured.");
        }

        Directory.CreateDirectory(settings.ProfileDirectory);

        using var playwright = await Playwright.CreateAsync();
        await using var context = await playwright.Chromium.LaunchPersistentContextAsync(
            settings.ProfileDirectory,
            new BrowserTypeLaunchPersistentContextOptions
            {
                Headless = settings.Headless,
                Timeout = settings.TimeoutSeconds * 1000
            });

        var page = context.Pages.FirstOrDefault() ?? await context.NewPageAsync();
        await page.GotoAsync(settings.NewPostUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = settings.TimeoutSeconds * 1000
        });

        var titleInput = page.Locator("input[placeholder='Title'], textarea[placeholder='Title']").First;
        if (await titleInput.CountAsync() == 0)
        {
            throw new InvalidOperationException("Substack login or post editor was not available.");
        }

        await titleInput.FillAsync(request.Title);

        var bodyEditor = page.Locator("[contenteditable='true']").First;
        if (await bodyEditor.CountAsync() == 0)
        {
            throw new InvalidOperationException("Substack body editor was not available.");
        }

        await bodyEditor.FillAsync(request.Subtitle is null
            ? request.BodyMarkdown
            : $"## {request.Subtitle}\n\n{request.BodyMarkdown}");

        var publishButton = page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).First;
        if (await publishButton.CountAsync() == 0)
        {
            publishButton = page.GetByText("Publish", new() { Exact = false }).First;
        }
        if (await publishButton.CountAsync() == 0)
        {
            throw new InvalidOperationException("Substack publish controls were not available.");
        }

        await publishButton.ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);

        var externalUrl = page.Url;
        if (!externalUrl.Contains("/publish", StringComparison.OrdinalIgnoreCase) &&
            !externalUrl.Contains("/p/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Substack did not return a published post URL.");
        }

        return new PublishingResult(externalUrl, null);
    }
}
