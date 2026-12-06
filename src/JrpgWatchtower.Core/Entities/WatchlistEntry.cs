using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.Core.Entities;

public class WatchlistEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? GameId { get; set; }
    public Guid? FranchiseId { get; set; }
    public WatchlistPriority Priority { get; set; } = WatchlistPriority.Medium;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Game? Game { get; set; }
    public Franchise? Franchise { get; set; }
    public ICollection<WatchlistAlias> Aliases { get; set; } = new List<WatchlistAlias>();
    public ICollection<ExcludedTopic> ExcludedTopics { get; set; } = new List<ExcludedTopic>();

    public void SetTarget(Guid? gameId, Guid? franchiseId)
    {
        if ((gameId is null) == (franchiseId is null))
        {
            throw new InvalidOperationException("A watchlist entry must reference exactly one game or franchise.");
        }

        GameId = gameId;
        FranchiseId = franchiseId;
    }
}

public class WatchlistAlias
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WatchlistEntryId { get; set; }
    public string Alias { get; set; } = string.Empty;
    public WatchlistEntry WatchlistEntry { get; set; } = null!;
}

public class ExcludedTopic
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WatchlistEntryId { get; set; }
    public string Topic { get; set; } = string.Empty;
    public WatchlistEntry WatchlistEntry { get; set; } = null!;
}
