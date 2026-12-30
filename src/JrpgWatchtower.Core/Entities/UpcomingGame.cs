using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Core.Entities;

public class UpcomingGame
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int SteamAppId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }

    // The last day of the period when only a month, quarter or year is known.
    public DateOnly? ReleaseDate { get; set; }
    public ReleasePrecision ReleasePrecision { get; set; }
    public DateOnly? PreviousReleaseDate { get; set; }
    public ReleasePrecision PreviousReleasePrecision { get; set; }
    public DateTimeOffset? ReleaseChangedAt { get; set; }
    public bool IsEarlyAccess { get; set; }

    public CombatStyle Combat { get; set; }
    public bool HasParty { get; set; }
    public string? PartyQuote { get; set; }
    public bool HasTownBuilding { get; set; }
    public string? TownBuildingQuote { get; set; }
    public string Players { get; set; } = string.Empty;

    public bool IsHidden { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
