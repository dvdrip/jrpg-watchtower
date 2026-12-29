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
    private const int MaxTrailingPunctuation = 20;
    private const int MatchTimeoutMilliseconds = 1000;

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

        try
        {
            Check(article.Title, allowedUrls);
            Check(article.Subtitle ?? string.Empty, allowedUrls);
            if (!Check(article.BodyMarkdown, allowedUrls))
            {
                throw new ArticleLinkException("The generated article does not link to a verified source.");
            }
        }
        catch (RegexMatchTimeoutException)
        {
            throw new ArticleLinkException("The links in the generated article could not be checked in time.");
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
                    throw new ArticleLinkException("The generated article contains raw HTML.");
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
            for (var trimmed = 0;
                 trimmed < MaxTrailingPunctuation && !IsAllowed(url, allowedUrls) && TrailingPunctuation.Contains(url[^1]);
                 trimmed++)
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

        foreach (Match match in PossibleHost().Matches(text))
        {
            CheckHosts(match.Groups["host"].Value, match.Groups["port"].Value, match.Groups["path"].Value, allowedUrls);
        }
    }

    private static void CheckHosts(string text, string port, string path, HashSet<string> allowedUrls)
    {
        var normalizedText = WideDot().Replace(text, ".");
        var hasForeignWideDot = normalizedText != text && !Ascii.IsValid(normalizedText);

        // Consecutive dots are an ellipsis, not part of a host.
        var hosts = normalizedText.Split("..", StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < hosts.Length; index++)
        {
            var host = hosts[index].Trim('.');
            var hostPath = index == hosts.Length - 1 ? path : string.Empty;
            if (LooksLikeDomain(host, hostPath.Length > 0, hasForeignWideDot) &&
                !IsVerifiedDomain(host, hostPath.Length > 0, host + port + hostPath, allowedUrls))
            {
                throw Unverified(host + port + hostPath);
            }
        }
    }

    private static bool LooksLikeDomain(string host, bool hasPath, bool hasForeignWideDot)
    {
        var labels = host.Split('.');
        if (labels.Length < 2)
        {
            return false;
        }

        if (labels[0].Equals("www", StringComparison.OrdinalIgnoreCase) ||
            labels.Any(label => label.StartsWith("xn--", StringComparison.OrdinalIgnoreCase)) ||
            labels.Skip(1).Any(CommonDomainEndings.Contains))
        {
            return true;
        }

        if (!hasPath)
        {
            return false;
        }

        // A capital usually means a missing space, as in "Dr.Mario/Kirby", and a wide dot
        // in Japanese text ends a sentence.
        var ending = labels[^1];
        return IpAddress().IsMatch(host) ||
               (!hasForeignWideDot &&
                ending.Length > 1 &&
                ending.All(char.IsLetter) &&
                !char.IsUpper(ending[0]) &&
                !FileExtensions.Contains(ending));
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

    private static ArticleLinkException Unverified(string? url) =>
        new($"The generated article links to an unverified URL: {url}");

    // Each pattern starts only at the beginning of a run, which keeps long unbroken text linear.
    [GeneratedRegex(
        @"(?<![a-z0-9+.-])(?>[a-z0-9+.-]+)://[^\s<>\[\]""`]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        MatchTimeoutMilliseconds)]
    private static partial Regex UrlWithScheme();

    [GeneratedRegex(@"\bwww\.[^\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
    private static partial Regex WebAddress();

    [GeneratedRegex(
        @"(?<![\p{L}\p{N}._%+-])(?>[\p{L}\p{N}._%+-]+)@(?>[\p{L}\p{N}-]+)[.。．｡][\p{L}\p{N}]",
        RegexOptions.None,
        MatchTimeoutMilliseconds)]
    private static partial Regex EmailAddress();

    [GeneratedRegex(
        @"(?<![\p{L}\p{N}.。．｡-])(?<host>(?>[\p{L}\p{N}.。．｡-]+))(?<port>:\d+)?(?<path>/[^\s<>\[\]""`]+)?",
        RegexOptions.None,
        MatchTimeoutMilliseconds)]
    private static partial Regex PossibleHost();

    [GeneratedRegex(@"\A\d{1,3}(\.\d{1,3}){3}\z", RegexOptions.None, MatchTimeoutMilliseconds)]
    private static partial Regex IpAddress();

    [GeneratedRegex("[。．｡]", RegexOptions.None, MatchTimeoutMilliseconds)]
    private static partial Regex WideDot();
}
