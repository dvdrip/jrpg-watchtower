using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TavernBoard.Application.Services;

namespace TavernBoard.Application.DTOs;

public sealed record DashboardSummaryDto(
    int ActiveWatchlistEntries,
    int ActiveSources,
    int TotalNewsItems,
    int DiscoveredLast24Hours,
    DateTimeOffset? LastSourceCheckAt);

public sealed record NewsListItemDto(
    Guid Id,
    string Title,
    string OriginalUrl,
    DateTimeOffset? PublishedAt,
    DateTimeOffset DiscoveredAt,
    IReadOnlyList<string> SourceNames,
    [property: JsonIgnore] int? SteamAppId);

public sealed record NewsDetailDto(
    Guid Id,
    string Title,
    string OriginalUrl,
    DateTimeOffset? PublishedAt,
    DateTimeOffset DiscoveredAt,
    IReadOnlyList<string> SourceNames,
    string? Description,
    IReadOnlyList<NewsItemSourceDto> Sources);

public sealed record NewsItemSourceDto(
    string Name,
    string Url,
    string? Title,
    bool IsPrimarySource,
    bool IsIndependentConfirmation);

public sealed record NewsQuery : PagedQuery
{
    public bool? WatchlistOnly { get; init; }

    [StringLength(RequestRules.MaxSearchLength)]
    public string? Search { get; init; }
}
