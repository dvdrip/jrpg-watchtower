using System.Text.Json.Serialization;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.DTOs;

public sealed record WatchlistCandidateDto(
    Guid EntryId,
    string Name,
    IReadOnlyCollection<string> Aliases,
    IReadOnlyCollection<string> ExcludedTopics);

public sealed record StoryClassificationRequest(
    string Title,
    string? Description,
    IReadOnlyCollection<WatchlistCandidateDto> Watchlist);

public sealed record StoryClassificationResponse(
    Guid? MatchedWatchlistEntryId,
    NewsCategory Category,
    int RelevanceScore,
    string Explanation,
    bool WorthResearch);

public sealed record StoryResearchRequest(string Title, string? Description, string OriginalUrl)
{
    // True when the title and description came from an official feed, and no other.
    [JsonIgnore]
    public bool IsOfficialPost { get; init; }

    [JsonIgnore]
    public DateTimeOffset? PublishedAt { get; init; }

    [JsonIgnore]
    public string? Publisher { get; init; }
}

public sealed record ResearchClaimDto(
    string Text,
    bool IsConfirmed,
    IReadOnlyCollection<string> SupportingSourceUrls)
{
    // Set by the app for official posts, so the article is about the biggest news in the post.
    public bool IsMainNews { get; init; }
}

public sealed record ResearchSourceDto(
    string Url,
    string Title,
    DateTimeOffset? PublishedAt)
{
    // Set from the web search results, never from the model's answer.
    public bool FoundBySearch { get; init; }

    // The feed an official post came from, such as "Baldur's Gate 3 (Steam)".
    public string? Publisher { get; init; }
}

public sealed record TrustedSourceDto(
    string Url,
    ReliabilityLevel Reliability,
    bool IsPrimarySource,
    bool IsIndependentConfirmation);

public sealed record StoryResearchResponse(
    string Summary,
    IReadOnlyCollection<ResearchClaimDto> Claims,
    IReadOnlyCollection<ResearchSourceDto> Sources,
    int ConfidenceScore,
    bool HasMaterialContradiction,
    bool IsRumor);

public sealed record EditorialEvaluationRequest(
    int RelevanceScore,
    StoryResearchResponse Research,
    bool AlreadyCovered);

public sealed record EditorialEvaluationResponse(
    int NewsworthinessScore,
    bool IsAlreadyCovered,
    bool DeservesArticle,
    string Explanation);

public sealed record ArticleWritingRequest(
    string OriginalTitle,
    IReadOnlyCollection<ResearchClaimDto> ConfirmedClaims,
    IReadOnlyCollection<ResearchSourceDto> Sources)
{
    public string? PreviousRejection { get; init; }
}

public sealed class VerifiedArticleWritingRequest
{
    internal VerifiedArticleWritingRequest(ArticleWritingRequest content)
    {
        Content = content;
    }

    public ArticleWritingRequest Content { get; }
}

public sealed record ArticleWritingResponse(
    string Title,
    string? Subtitle,
    string BodyMarkdown,
    string WritingModel);

public sealed record PublishingRequest(
    Guid ArticleId,
    string Title,
    string? Subtitle,
    string BodyMarkdown);

public sealed record PublishingResult(
    string? ExternalUrl,
    string? ExternalPostId);

public sealed record VerificationDecision(
    VerificationStatus Status,
    string Explanation);

public sealed class EditorialThresholdOptions
{
    public const string SectionName = "Editorial";

    public int MinimumRelevanceScore { get; set; } = 70;
    public int MinimumNewsworthinessScore { get; set; } = 65;
}
