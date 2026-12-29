using System.ComponentModel.DataAnnotations;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.DTOs;

public sealed record DashboardSummaryDto(
    int ActiveWatchlistEntries,
    int ActiveSources,
    int TotalNewsItems,
    int DiscoveredLast24Hours,
    IReadOnlyDictionary<ProcessingStatus, int> NewsByProcessingStatus,
    IReadOnlyDictionary<VerificationStatus, int> NewsByVerificationStatus,
    IReadOnlyDictionary<ArticleStatus, int> ArticlesByStatus,
    IReadOnlyDictionary<PublicationStatus, int> PublicationsByStatus,
    DateTimeOffset? LastSourceCheckAt,
    IReadOnlyList<JobDto> RecentFailures);

public sealed record JobDto(
    Guid Id,
    Guid? NewsItemId,
    string? NewsItemTitle,
    ProcessingJobType JobType,
    ProcessingJobStatus Status,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? ErrorMessage);

public sealed record NewsListItemDto(
    Guid Id,
    string Title,
    string OriginalUrl,
    DateTimeOffset? PublishedAt,
    DateTimeOffset DiscoveredAt,
    NewsCategory Category,
    int RelevanceScore,
    VerificationStatus VerificationStatus,
    ProcessingStatus ProcessingStatus,
    IReadOnlyList<string> SourceNames);

public sealed record NewsDetailDto(
    Guid Id,
    string Title,
    string OriginalUrl,
    DateTimeOffset? PublishedAt,
    DateTimeOffset DiscoveredAt,
    NewsCategory Category,
    int RelevanceScore,
    VerificationStatus VerificationStatus,
    ProcessingStatus ProcessingStatus,
    IReadOnlyList<string> SourceNames,
    string? Description,
    IReadOnlyList<NewsItemSourceDto> Sources,
    NewsResearchDto? Research,
    Guid? ArticleId,
    IReadOnlyList<JobDto> Jobs);

public sealed record NewsItemSourceDto(
    string Name,
    string Url,
    string? Title,
    bool IsPrimarySource,
    bool IsIndependentConfirmation);

public sealed record NewsResearchDto(
    string Summary,
    IReadOnlyList<NewsResearchClaimDto> Claims,
    IReadOnlyList<NewsResearchSourceDto> Sources,
    int ConfidenceScore,
    VerificationStatus VerificationStatus,
    DateTimeOffset? CompletedAt);

public sealed record NewsResearchClaimDto(
    string Statement,
    bool IsConfirmed,
    IReadOnlyList<string> SupportingSourceUrls);

public sealed record NewsResearchSourceDto(string Title, string Url);

public sealed record PublicationDto(
    Guid Id,
    Guid ArticleId,
    string ArticleTitle,
    string Platform,
    PublicationStatus Status,
    string? ExternalUrl,
    DateTimeOffset? PublishedAt,
    string? LastError);

public sealed record ArticleListItemDto(
    Guid Id,
    Guid NewsItemId,
    string Title,
    string? Subtitle,
    ArticleStatus Status,
    string WritingModel,
    DateTimeOffset GeneratedAt,
    PublicationDto? LatestPublication);

public sealed record ArticleDetailDto(
    Guid Id,
    Guid NewsItemId,
    string Title,
    string? Subtitle,
    ArticleStatus Status,
    string WritingModel,
    DateTimeOffset GeneratedAt,
    PublicationDto? LatestPublication,
    string BodyMarkdown,
    IReadOnlyList<PublicationDto> Publications);

public sealed record NewsQuery : PagedQuery
{
    public ProcessingStatus? ProcessingStatus { get; init; }
    public VerificationStatus? VerificationStatus { get; init; }
    public bool? WatchlistOnly { get; init; }

    [StringLength(RequestRules.MaxSearchLength)]
    public string? Search { get; init; }
}

public sealed record ArticleQuery : PagedQuery
{
    public ArticleStatus? Status { get; init; }
}

public sealed record PublicationQuery : PagedQuery
{
    public PublicationStatus? Status { get; init; }
}

public sealed record JobQuery : PagedQuery
{
    public ProcessingJobType? JobType { get; init; }
    public ProcessingJobStatus? Status { get; init; }
}
