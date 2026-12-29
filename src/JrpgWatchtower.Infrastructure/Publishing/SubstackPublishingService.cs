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
        if (!settings.IsConfigured)
        {
            throw new ArticleNotPublishedException("Substack:NewPostUrl must be an absolute HTTP(S) URL.");
        }

        IPlaywright? playwright = null;
        IBrowserContext? context = null;
        try
        {
            IPage page;
            try
            {
                Directory.CreateDirectory(settings.ProfileDirectory);
                playwright = await Playwright.CreateAsync();
                context = await playwright.Chromium.LaunchPersistentContextAsync(
                    settings.ProfileDirectory,
                    new BrowserTypeLaunchPersistentContextOptions
                    {
                        Headless = settings.Headless,
                        Timeout = settings.TimeoutSeconds * 1000
                    });
                page = context.Pages.FirstOrDefault() ?? await context.NewPageAsync();
            }
            catch (Exception exception)
            {
                throw new ArticleNotPublishedException(
                    $"The browser for Substack publishing could not be started: {exception.Message}",
                    exception);
            }

            var postUrl = await SubstackEditorAutomation.PublishAsync(
                page,
                settings.NewPostUrl!,
                request,
                TimeSpan.FromSeconds(settings.TimeoutSeconds),
                cancellationToken);
            return new PublishingResult(postUrl, null);
        }
        finally
        {
            if (context is not null)
            {
                await context.DisposeAsync();
            }

            playwright?.Dispose();
        }
    }
}
