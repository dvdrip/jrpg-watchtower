using System.Net;
using System.Net.Http.Json;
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

    [Fact]
    public async Task Lists_KeepReleasedGamesApartFromUpcomingOnes()
    {
        var released = Game(2, "Metaphor", new(2024, 10, 11), ReleasePrecision.Day);
        released.IsReleased = true;
        released.Match = 2;
        released.ReviewPercent = 89;
        await Fixture.SeedAsync(Game(1, "Suikoden STAR LEAP", null, ReleasePrecision.Unknown), released);

        Assert.Equal(["Suikoden STAR LEAP"], Strings(await GetAsync("/api/upcoming-games"), "title"));
        var game = Assert.Single((await GetAsync("/api/released-games")).EnumerateArray());
        Assert.Equal("Metaphor", game.GetProperty("title").GetString());
        Assert.Equal(89, game.GetProperty("reviewPercent").GetInt32());
        Assert.False(game.GetProperty("isRecent").GetBoolean());
        Assert.False(game.GetProperty("isWishlisted").GetBoolean());
    }

    [Fact]
    public async Task Hidden_CanBeSetAndUndone()
    {
        var game = Game(1, "Astonishia Story", null, ReleasePrecision.Unknown);
        await Fixture.SeedAsync(game);
        var url = $"/api/upcoming-games/{game.Id}/hidden";

        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsJsonAsync(url, new { isHidden = true })).StatusCode);
        Assert.True((await GetAsync("/api/upcoming-games"))[0].GetProperty("isHidden").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsJsonAsync(url, new { isHidden = false })).StatusCode);
        Assert.False((await GetAsync("/api/upcoming-games"))[0].GetProperty("isHidden").GetBoolean());
    }

    [Fact]
    public async Task Hidden_RejectsAMissingValueAndAnUnknownGame()
    {
        await AssertInvalidAsync(
            await Client.PutAsJsonAsync($"/api/upcoming-games/{Guid.NewGuid()}/hidden", new { }), "isHidden");
        await AssertProblemAsync(
            await Client.PutAsJsonAsync($"/api/upcoming-games/{Guid.NewGuid()}/hidden", new { isHidden = true }),
            HttpStatusCode.NotFound);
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
