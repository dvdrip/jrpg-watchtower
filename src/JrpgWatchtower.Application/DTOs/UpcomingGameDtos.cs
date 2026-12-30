using System.ComponentModel.DataAnnotations;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.DTOs;

public sealed record UpcomingGameDto(
    Guid Id,
    int SteamAppId,
    string Title,
    string Summary,
    string? ImageUrl,
    DateOnly? ReleaseDate,
    ReleasePrecision ReleasePrecision,
    DateOnly? PreviousReleaseDate,
    ReleasePrecision PreviousReleasePrecision,
    DateTimeOffset? ReleaseChangedAt,
    bool IsEarlyAccess,
    CombatStyle Combat,
    bool HasParty,
    string? PartyQuote,
    string? PartySize,
    bool? HasRecruiting,
    string? RecruitCount,
    bool IsRecruitCountSpoiler,
    bool? HasTownBuilding,
    string? TownBuildingQuote,
    string Players,
    bool IsHidden);

public sealed record ReleasedGameDto(
    Guid Id,
    int SteamAppId,
    string Title,
    string Summary,
    string? ImageUrl,
    DateOnly ReleaseDate,
    bool IsRecent,
    bool IsWishlisted,
    int? ReviewPercent,
    int? ReviewCount,
    bool IsEarlyAccess,
    CombatStyle Combat,
    bool HasParty,
    string? PartyQuote,
    string? PartySize,
    bool? HasRecruiting,
    string? RecruitCount,
    bool IsRecruitCountSpoiler,
    bool? HasTownBuilding,
    string? TownBuildingQuote,
    string Players,
    bool IsHidden);

public sealed record HideUpcomingGameRequest
{
    [Required]
    public bool? IsHidden { get; init; }
}
