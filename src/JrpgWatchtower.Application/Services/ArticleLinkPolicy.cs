using System.Text;
using System.Text.RegularExpressions;
using JrpgWatchtower.Application.DTOs;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JrpgWatchtower.Application.Services;

public static partial class ArticleLinkPolicy
{
    private const string TrailingPunctuation = ".,;:!?*_~|)'";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAutoLinks()
        .UsePreciseSourceLocation()
        .Build();

    // Leaves out endings that are also English words, such as "it" or "news".
    private static readonly HashSet<string> CommonDomainEndings = new(StringComparer.OrdinalIgnoreCase)
    {
        "com", "net", "org", "info", "biz", "io", "gg", "tv", "co", "xyz", "dev", "app",
        "jp", "uk", "de", "fr", "ru", "cn", "kr", "eu", "ca", "au", "ly", "cc"
    };

    private static readonly HashSet<string> FileExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "js", "ts", "json", "txt", "exe", "dll", "zip", "png", "jpg"
    };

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
        var sourceText = markdown.ToCharArray();
        var renderedText = new StringBuilder();
        foreach (var node in Markdown.Parse(markdown, Pipeline).Descendants())
        {
            switch (node)
            {
                case HtmlBlock or HtmlInline:
                    throw new InvalidOperationException("The generated article contains raw HTML.");
                case LinkInline link:
                    EnsureAllowed(link.Url, allowedUrls);
                    hasLink |= !link.IsImage;
                    BlankUrl(link, markdown, sourceText, allowedUrls);
                    break;
                case AutolinkInline autolink:
                    EnsureAllowed(autolink.Url, allowedUrls);
                    hasLink = true;
                    break;
                case CodeBlock code:
                    AppendCode(code.Lines.ToString(), renderedText);
                    break;
                case LeafBlock { Inline: { } inlines }:
                    AppendInlines(inlines, renderedText);
                    renderedText.Append('\n');
                    break;
            }
        }

        // The editor receives the Markdown source and may turn plain text into links.
        CheckPlainText(new string(sourceText), allowedUrls);
        CheckPlainText(renderedText.ToString(), allowedUrls);
        return hasLink;
    }

    // Only the target is blanked: a label or title can hold another URL.
    private static void BlankUrl(LinkInline link, string markdown, char[] text, HashSet<string> allowedUrls)
    {
        var span = link.UrlSpan;
        if (!link.IsAutoLink &&
            span.Start >= 0 &&
            span.Length > 0 &&
            span.End < markdown.Length &&
            IsAllowed(markdown.Substring(span.Start, span.Length).Trim('<', '>'), allowedUrls))
        {
            Array.Fill(text, ' ', span.Start, span.Length);
        }
    }

    private static void AppendInlines(ContainerInline inlines, StringBuilder renderedText)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    renderedText.Append(literal.Content.AsSpan());
                    break;
                case HtmlEntityInline entity:
                    renderedText.Append(entity.Transcoded.AsSpan());
                    break;
                case CodeInline code:
                    AppendCode(code.Content, renderedText);
                    break;
                case LineBreakInline or AutolinkInline or LinkInline { IsAutoLink: true }:
                    renderedText.Append(' ');
                    break;
                case ContainerInline container:
                    AppendInlines(container, renderedText);
                    break;
            }
        }
    }

    private static void AppendCode(string code, StringBuilder renderedText)
    {
        if (UrlWithScheme().Match(code) is { Success: true } url)
        {
            throw Unverified(url.Value);
        }

        if (WebAddress().Match(code) is { Success: true } address)
        {
            throw Unverified(address.Value);
        }

        renderedText.Append(' ').Append(code).Append(' ');
    }

    private static void CheckPlainText(string text, HashSet<string> allowedUrls)
    {
        text = UrlWithScheme().Replace(text, match =>
        {
            var url = match.Value;
            while (!IsAllowed(url, allowedUrls) && TrailingPunctuation.Contains(url[^1]))
            {
                url = url[..^1];
            }

            EnsureAllowed(url, allowedUrls);
            return " " + match.Value[url.Length..];
        });

        if (EmailAddress().Match(text) is { Success: true } email)
        {
            throw Unverified(email.Value);
        }

        foreach (Match match in Domain().Matches(text))
        {
            var host = match.Groups["host"].Value;
            var hasPath = match.Groups["path"].Success;
            if (LooksLikeDomain(host, hasPath) && !IsVerifiedDomain(host, hasPath, match.Value, allowedUrls))
            {
                throw Unverified(match.Value);
            }
        }
    }

    private static bool LooksLikeDomain(string host, bool hasPath)
    {
        var labels = host.Split('.');
        if (labels[0].Equals("www", StringComparison.OrdinalIgnoreCase) ||
            labels.Skip(1).Any(CommonDomainEndings.Contains))
        {
            return true;
        }

        // A capital usually means a missing space, as in "Dr.Mario/Kirby".
        var ending = labels[^1];
        return hasPath && !char.IsUpper(ending[0]) && !FileExtensions.Contains(ending);
    }

    private static bool IsVerifiedDomain(string host, bool hasPath, string address, HashSet<string> allowedUrls) =>
        hasPath
            ? IsAllowed("https://" + address.TrimEnd(TrailingPunctuation.ToCharArray()), allowedUrls)
            : allowedUrls.Any(url => WithoutWww(new Uri(url).IdnHost)
                .Equals(WithoutWww(host), StringComparison.OrdinalIgnoreCase));

    private static string WithoutWww(string host) =>
        host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;

    private static bool IsAllowed(string? url, HashSet<string> allowedUrls) =>
        SourceUrl.TryNormalize(url, out var normalizedUrl) && allowedUrls.Contains(normalizedUrl);

    private static void EnsureAllowed(string? url, HashSet<string> allowedUrls)
    {
        if (!IsAllowed(url, allowedUrls))
        {
            throw Unverified(url);
        }
    }

    private static InvalidOperationException Unverified(string? url) =>
        new($"The generated article links to an unverified URL: {url}");

    [GeneratedRegex(@"[a-z][a-z0-9+.-]*://[^\s<>\[\]""`]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlWithScheme();

    [GeneratedRegex(@"\bwww\.[^\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WebAddress();

    [GeneratedRegex(@"[\p{L}\p{N}._%+-]+@[\p{L}\p{N}-]+(\.[\p{L}\p{N}-]+)+")]
    private static partial Regex EmailAddress();

    [GeneratedRegex(@"(?<host>[\p{L}\p{N}-]+(\.[\p{L}\p{N}-]+)*\.\p{L}{2,})(?![\p{L}\p{N}-])(:\d+)?(?<path>/[^\s<>\[\]""`]+)?")]
    private static partial Regex Domain();
}
