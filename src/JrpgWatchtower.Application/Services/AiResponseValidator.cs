using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.Services;

public static class AiResponseValidator
{
    public static void ValidateClassification(
        StoryClassificationRequest request,
        StoryClassificationResponse response)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(request.Watchlist);
        if (!Enum.IsDefined(response.Category))
        {
            throw new ArgumentException("The classification category is invalid.", nameof(response));
        }

        if (response.RelevanceScore is < 0 or > 100)
        {
            throw new ArgumentException("The relevance score must be between 0 and 100.", nameof(response));
        }

        if (string.IsNullOrWhiteSpace(response.Explanation))
        {
            throw new ArgumentException("A classification explanation is required.", nameof(response));
        }

        if (response.MatchedWatchlistEntryId is Guid matchedId &&
            !request.Watchlist.Any(candidate => candidate.EntryId == matchedId))
        {
            throw new ArgumentException("The match must reference an entry from the supplied watchlist.", nameof(response));
        }

        if (response.MatchedWatchlistEntryId is null && response.WorthResearch)
        {
            throw new ArgumentException("A story without a watchlist match cannot be marked for research.", nameof(response));
        }
    }

    public static void ValidateResearch(StoryResearchResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (string.IsNullOrWhiteSpace(response.Summary))
        {
            throw new ArgumentException("A research summary is required.", nameof(response));
        }

        if (response.ConfidenceScore is < 0 or > 100)
        {
            throw new ArgumentException("The confidence score must be between 0 and 100.", nameof(response));
        }

        if (response.Claims.Count == 0)
        {
            throw new ArgumentException("Research must contain at least one claim.", nameof(response));
        }

        if (response.Sources.Count == 0)
        {
            throw new ArgumentException("Research must identify at least one source.", nameof(response));
        }

        foreach (var source in response.Sources)
        {
            if (!Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                string.IsNullOrWhiteSpace(source.Title))
            {
                throw new ArgumentException("Each research source must have a valid HTTP(S) URL and title.", nameof(response));
            }
        }

        var sourceUrls = response.Sources
            .Select(source => NormalizeSourceUrl(source.Url))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var claim in response.Claims)
        {
            if (string.IsNullOrWhiteSpace(claim.Text))
            {
                throw new ArgumentException("Each research claim must have text.", nameof(response));
            }

            if (claim.IsConfirmed &&
                (claim.SupportingSourceUrls.Count == 0 ||
                 claim.SupportingSourceUrls.Any(url => !sourceUrls.Contains(NormalizeSourceUrl(url)))))
            {
                throw new ArgumentException("Every confirmed claim must cite sources present in the research report.", nameof(response));
            }
        }
    }

    public static void ValidateEditorialEvaluation(EditorialEvaluationResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.NewsworthinessScore is < 0 or > 100)
        {
            throw new ArgumentException("The newsworthiness score must be between 0 and 100.", nameof(response));
        }

        if (string.IsNullOrWhiteSpace(response.Explanation))
        {
            throw new ArgumentException("An editorial explanation is required.", nameof(response));
        }

        if (response.IsAlreadyCovered && response.DeservesArticle)
        {
            throw new ArgumentException("An already-covered story cannot be marked as deserving a new article.", nameof(response));
        }
    }

    public static void ValidateArticleWritingResponse(ArticleWritingResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (string.IsNullOrWhiteSpace(response.Title) ||
            response.Title.Length > 500 ||
            response.Subtitle?.Length > 500 ||
            string.IsNullOrWhiteSpace(response.BodyMarkdown) ||
            string.IsNullOrWhiteSpace(response.WritingModel))
        {
            throw new ArgumentException("The generated article must include a title, body, and writing model; title and subtitle are limited to 500 characters.", nameof(response));
        }
    }

    private static string NormalizeSourceUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return value;
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        return $"{uri.Scheme.ToLowerInvariant()}://{uri.IdnHost.ToLowerInvariant()}{(path.Length == 0 ? "/" : path)}";
    }
}
