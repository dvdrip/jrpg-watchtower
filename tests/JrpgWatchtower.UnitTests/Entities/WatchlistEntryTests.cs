using JrpgWatchtower.Core.Entities;

namespace JrpgWatchtower.UnitTests.Entities;

public class WatchlistEntryTests
{
    [Fact]
    public void SetTarget_WithBothTargets_Throws()
    {
        var entry = new WatchlistEntry();

        var exception = Assert.Throws<InvalidOperationException>(
            () => entry.SetTarget(Guid.NewGuid(), Guid.NewGuid()));

        Assert.Contains("exactly one", exception.Message);
    }

    [Fact]
    public void SetTarget_WithNoTarget_Throws()
    {
        var entry = new WatchlistEntry();

        Assert.Throws<InvalidOperationException>(() => entry.SetTarget(null, null));
    }

    [Fact]
    public void SetTarget_WithGameOnly_SetsGameTarget()
    {
        var entry = new WatchlistEntry();
        var gameId = Guid.NewGuid();

        entry.SetTarget(gameId, null);

        Assert.Equal(gameId, entry.GameId);
        Assert.Null(entry.FranchiseId);
    }
}
