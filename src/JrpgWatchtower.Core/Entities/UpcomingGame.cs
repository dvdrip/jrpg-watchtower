using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Core.Entities;

// A game to look forward to, or one that is already out.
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
    public string? PartySize { get; set; }

    // False only when someone checked. Null when nothing says.
    public bool? HasRecruiting { get; set; }
    public string? RecruitCount { get; set; }
    public bool IsRecruitCountSpoiler { get; set; }
    public bool? HasTownBuilding { get; set; }
    public string? TownBuildingQuote { get; set; }
    public string Players { get; set; } = string.Empty;

    public bool IsReleased { get; set; }
    public int? ReviewPercent { get; set; }
    public int? ReviewCount { get; set; }

    // How well a suggested game fits the wishlist and reviews. Empty for games on the wishlist itself.
    public double? Match { get; set; }

    public bool IsHidden { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
