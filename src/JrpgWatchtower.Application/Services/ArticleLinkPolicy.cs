using System.Text.RegularExpressions;
using JrpgWatchtower.Application.DTOs;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JrpgWatchtower.Application.Services;

public static partial class ArticleLinkPolicy
{
    private const string TrailingPunctuation = ".,;:!?*_~|)'";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAutoLinks().Build();

    public static void EnsureOnlyVerifiedLinks(
        ArticleWritingResponse article,
        IEnumerable<ResearchSourceDto> verifiedSources)
    {
        var allowedUrls = verifiedSources
            .Select(source => SourceUrl.Normalize(source.Url))
            .ToHashSet(StringComparer.Ordinal);

        Check(article.Title, allowedUrls);
        Check(article.Subtitle ?? string.Empty, allowedUrls);
        if (!Check(article.BodyMarkdown, allowedUrls))
        {
            throw new InvalidOperationException("The generated article does not link to a verified source.");
        }
    }

    // Returns whether the text has at least one link that is not an image.
    private static bool Check(string markdown, HashSet<string> allowedUrls)
    {
        var hasLink = false;
        foreach (var node in Markdown.Parse(markdown, Pipeline).Descendants())
        {
            switch (node)
            {
                case HtmlBlock or HtmlInline:
                    throw new InvalidOperationException("The generated article contains raw HTML.");
                case LinkInline link:
                    EnsureAllowed(link.Url, allowedUrls);
                    hasLink |= !link.IsImage;
                    break;
                case AutolinkInline autolink:
                    EnsureAllowed(autolink.Url, allowedUrls);
                    hasLink = true;
                    break;
            }
        }

        // The editor may link URLs that Markdown leaves as text, such as those in code.
        foreach (Match match in BareUrl().Matches(markdown))
        {
            var url = match.Value;
            while (!IsAllowed(url, allowedUrls) && TrailingPunctuation.Contains(url[^1]))
            {
                url = url[..^1];
            }

            EnsureAllowed(url, allowedUrls);
        }

        return hasLink;
    }

    private static bool IsAllowed(string? url, HashSet<string> allowedUrls) =>
        SourceUrl.TryNormalize(url, out var normalizedUrl) && allowedUrls.Contains(normalizedUrl);

    private static void EnsureAllowed(string? url, HashSet<string> allowedUrls)
    {
        if (!IsAllowed(url, allowedUrls))
        {
            throw new InvalidOperationException($"The generated article links to an unverified URL: {url}");
        }
    }

    [GeneratedRegex(@"https?://[^\s<>\[\]""`]+", RegexOptions.IgnoreCase)]
    private static partial Regex BareUrl();
}
