using System.Text.RegularExpressions;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using Microsoft.Playwright;

namespace JrpgWatchtower.Infrastructure.Publishing;

// Button names have not been checked against a live Substack account.
public static partial class SubstackEditorAutomation
{
    public static async Task<string> PublishAsync(
        IPage page,
        string newPostUrl,
        PublishingRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        page.SetDefaultTimeout((float)timeout.TotalMilliseconds);
        page.SetDefaultNavigationTimeout((float)timeout.TotalMilliseconds);

        ILocator finalButton;
        HashSet<string> linksBeforePublishing;
        var step = "opening the editor";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await page.GotoAsync(newPostUrl, new() { WaitUntil = WaitUntilState.DOMContentLoaded });

            step = "waiting for the title field (is the browser profile logged in to Substack?)";
            await page.Locator("input[placeholder='Title'], textarea[placeholder='Title']").First
                .FillAsync(request.Title);

            step = "filling in the article body";
            cancellationToken.ThrowIfCancellationRequested();
            await page.Locator("[contenteditable='true']").First.FillAsync(request.Subtitle is null
                ? request.BodyMarkdown
                : $"## {request.Subtitle}\n\n{request.BodyMarkdown}");

            step = "waiting for the publish controls";
            cancellationToken.ThrowIfCancellationRequested();
            var continueButton = page.GetByRole(AriaRole.Button, new() { Name = "Continue", Exact = true }).First;
            finalButton = page.GetByRole(AriaRole.Button, new() { NameRegex = FinalButtonName() }).First;
            await continueButton.Or(finalButton).First.WaitForAsync();
            if (await continueButton.IsVisibleAsync())
            {
                await continueButton.ClickAsync();
            }

            step = "waiting for the final publish button";
            // Trial waits until the button is clickable without clicking it.
            await finalButton.ClickAsync(new() { Trial = true });
            linksBeforePublishing = [.. await GetPublicPostLinksAsync(page)];
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception exception)
        {
            throw new ArticleNotPublishedException(
                $"Substack publishing stopped before the final publish click, while {step}: {exception.Message}",
                exception);
        }

        // The post may be public from here on, so cancellation is ignored.
        await finalButton.ClickAsync();
        return await WaitForPublicPostAsync(page, request.Title, linksBeforePublishing, timeout);
    }

    private static async Task<string> WaitForPublicPostAsync(
        IPage page,
        string title,
        HashSet<string> ignoredLinks,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        var promptAnswered = false;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (SubstackPostUrl.TryGetPublicPost(page.Url, out var currentUrl))
                {
                    return currentUrl;
                }

                var skipButtons = page
                    .GetByRole(AriaRole.Button, new() { Name = "Publish without buttons", Exact = true }).First;
                if (!promptAnswered && await skipButtons.IsVisibleAsync())
                {
                    promptAnswered = true;
                    await skipButtons.ClickAsync();
                }

                // Other posts can be linked too, so check that the link leads to this article.
                foreach (var link in await GetPublicPostLinksAsync(page))
                {
                    if (ignoredLinks.Add(link) && await ShowsTitleAsync(page.Context, link, title))
                    {
                        return link;
                    }
                }
            }
            catch (PlaywrightException)
            {
                // The page may be navigating; try again.
            }

            await Task.Delay(250);
        }

        throw new InvalidOperationException(
            $"The final publish button was clicked, but no public post address appeared (last page: {page.Url}).");
    }

    private static async Task<bool> ShowsTitleAsync(IBrowserContext context, string url, string title)
    {
        var postPage = await context.NewPageAsync();
        try
        {
            await postPage.GotoAsync(url, new() { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 15_000 });
            await postPage.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true }).First
                .WaitForAsync(new() { Timeout = 5_000 });
            return SubstackPostUrl.TryGetPublicPost(postPage.Url, out _);
        }
        catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
        {
            return false;
        }
        finally
        {
            await postPage.CloseAsync();
        }
    }

    private static async Task<IReadOnlyCollection<string>> GetPublicPostLinksAsync(IPage page)
    {
        var links = await page.Locator("a[href]")
            .EvaluateAllAsync<string[]>("elements => elements.map(element => String(element.href))");
        return links
            .Select(link => SubstackPostUrl.TryGetPublicPost(link, out var postUrl) ? postUrl : null)
            .OfType<string>()
            .Distinct()
            .ToArray();
    }

    [GeneratedRegex(@"^\s*(Publish|Publish now|Send to everyone now)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex FinalButtonName();
}
