using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.IntegrationTests;

public class UpcomingGamesApiTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task List_PutsTheNextReleaseFirstAndUndatedGamesLast()
    {
        await Fixture.SeedAsync(
            Game(1, "Undated", null, ReleasePrecision.Unknown),
            Game(2, "Some day in 2027", new(2027, 12, 31), ReleasePrecision.Year),
            Game(3, "February", new(2027, 2, 4), ReleasePrecision.Day));

        var games = await GetAsync("/api/upcoming-games");

        Assert.Equal(["February", "Some day in 2027", "Undated"], Strings(games, "title"));
        Assert.Equal("2027-02-04", games[0].GetProperty("releaseDate").GetString());
        Assert.Equal("Day", games[0].GetProperty("releasePrecision").GetString());
        Assert.Equal("TurnBased", games[0].GetProperty("combat").GetString());
    }

    private static UpcomingGame Game(int id, string title, DateOnly? date, ReleasePrecision precision) => new()
    {
        SteamAppId = id,
        Title = title,
        ReleaseDate = date,
        ReleasePrecision = precision,
        Combat = CombatStyle.TurnBased
    };
}
