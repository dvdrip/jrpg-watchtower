using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Application.DTOs;

public sealed record UpcomingGameDto(
    Guid Id,
    int SteamAppId,
    string Title,
    string Summary,
    DateOnly? ReleaseDate,
    ReleasePrecision ReleasePrecision,
    DateOnly? PreviousReleaseDate,
    ReleasePrecision PreviousReleasePrecision,
    DateTimeOffset? ReleaseChangedAt,
    bool IsEarlyAccess,
    CombatStyle Combat,
    bool HasParty,
    string? PartyQuote,
    bool HasTownBuilding,
    string? TownBuildingQuote,
    string Players);
