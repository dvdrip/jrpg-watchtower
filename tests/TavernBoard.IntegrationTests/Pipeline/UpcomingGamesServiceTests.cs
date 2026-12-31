using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;
using TavernBoard.Core.Entities;
using TavernBoard.Core.Enums;
using TavernBoard.Infrastructure.Steam;

namespace TavernBoard.IntegrationTests.Pipeline;

public class UpcomingGamesServiceTests : PipelineTest
{
    // March 4, 2027 05:00 UTC, which is still March 3 on Steam.
    private const long March3 = 1804136400;
    private const long June1 = March3 + (90 * 86400);

    [SqlFact]
    public async Task Refresh_SavesOnlyUnreleasedRpgs()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Eternal Anima", March3, "date_full");
        steam.Items[2] = Item(2, "Stronghold", March3, "date_full", tag: 3);
        steam.Items[3] = Item(3, "Old RPG", March3, null, comingSoon: false);
        steam.Items[4] = Item(4, "Suikoden", null, "text_tba", art: null);

        var games = await RefreshAsync(steam);

        Assert.Equal(["Eternal Anima", "Suikoden"], games.Select(game => game.Title));
        Assert.Equal(new DateOnly(2027, 3, 3), games[0].ReleaseDate);
        Assert.Equal(ReleasePrecision.Day, games[0].ReleasePrecision);
        Assert.Equal(CombatStyle.TurnBased, games[0].Combat);
        Assert.Equal("Recruit seven heroes.", games[0].PartyQuote);
        Assert.Null(games[0].PartySize);
        Assert.Equal("7", games[0].RecruitCount);
        Assert.Equal("Single-player, Online co-op", games[0].Players);
        Assert.Null(games[0].ReleaseChangedAt);
        Assert.Null(games[1].ReleaseDate);
        Assert.Equal(
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/1/abc/header.jpg?t=5",
            games[0].ImageUrl);
        Assert.Null(games[1].ImageUrl);
    }

    [SqlFact]
    public async Task Refresh_FillsInWhatSteamLeavesOut()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Eternal Anima", March3, "date_full");
        steam.Items[2593290] = Item(2593290, "Dragon's Dogma 2", March3, "date_full");
        steam.Items[1173820] = Item(1173820, "Final Fantasy VI", March3, "date_full");
        steam.Items[2358720] = Item(2358720, "Wukong", March3, "date_full");

        var games = await RefreshAsync(steam);

        Assert.Equal(["Dragon's Dogma 2", "Eternal Anima", "Final Fantasy VI", "Wukong"], games.Select(game => game.Title));
        Assert.Equal("You + 3", games[0].PartySize);
        Assert.True(games[0].HasParty);
        Assert.True(games[0].HasRecruiting);
        Assert.Equal("7", games[0].RecruitCount);
        Assert.False(games[0].IsRecruitCountSpoiler);
        Assert.Null(games[1].PartySize);
        Assert.Null(games[1].HasTownBuilding);
        Assert.True(games[2].IsRecruitCountSpoiler);
        Assert.Equal("Solo", games[3].PartySize);
        Assert.False(games[3].HasParty);
        Assert.False(games[3].HasRecruiting);
        Assert.Null(games[3].RecruitCount);
    }

    [SqlFact]
    public async Task Refresh_RemembersTheOldDateWhenItMoves()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", null, "text_tba");
        await RefreshAsync(steam);
        Assert.Null(Assert.Single(await RefreshAsync(steam)).ReleaseChangedAt);

        steam.Items[1] = Item(1, "Suikoden", March3, "date_month");
        var game = Assert.Single(await RefreshAsync(steam));

        Assert.NotNull(game.ReleaseChangedAt);
        Assert.Null(game.PreviousReleaseDate);
        Assert.Equal(ReleasePrecision.Month, game.ReleasePrecision);
    }

    [SqlFact]
    public async Task Refresh_KeepsThePreviousDateWhenAGameIsDelayed()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", March3, "date_full");
        await RefreshAsync(steam);

        steam.Items[1] = Item(1, "Suikoden", March3 + (90 * 86400), "date_quarter");
        var game = Assert.Single(await RefreshAsync(steam));

        Assert.Equal(new DateOnly(2027, 3, 3), game.PreviousReleaseDate);
        Assert.Equal(ReleasePrecision.Day, game.PreviousReleasePrecision);
        Assert.Equal(new DateOnly(2027, 6, 1), game.ReleaseDate);
        Assert.Equal(ReleasePrecision.Quarter, game.ReleasePrecision);
    }

    [SqlFact]
    public async Task Refresh_KeepsHiddenGamesHidden()
    {
        await SeedAsync(new UpcomingGame { SteamAppId = 1, Title = "Old title", IsHidden = true });
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Astonishia Story", March3, "date_full");

        var game = Assert.Single(await RefreshAsync(steam));

        Assert.Equal("Astonishia Story", game.Title);
        Assert.True(game.IsHidden);
    }

    [SqlFact]
    public async Task Refresh_DropsAGameSteamHasNotConfirmedForAWeek()
    {
        await SeedAsync(
            new UpcomingGame { SteamAppId = 1, Title = "Taken down", UpdatedAt = DateTimeOffset.UtcNow.AddDays(-8) },
            new UpcomingGame { SteamAppId = 2, Title = "Missing since today", UpdatedAt = DateTimeOffset.UtcNow.AddHours(-1) });
        var steam = new FakeSteam();
        steam.Items[1] = new { appid = 1, success = 2 };
        steam.Items[2] = new { appid = 2, success = 2 };

        Assert.Equal("Missing since today", Assert.Single(await RefreshAsync(steam)).Title);
    }

    [SqlFact]
    public async Task Refresh_SkipsDemosAndSoundtracksButKeepsExpansions()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden Demo", March3, "date_full", type: 1);
        steam.Items[2] = Item(2, "Suikoden Digital Soundtrack", March3, "date_full", type: 4);
        steam.Items[3] = Item(3, "Songs of the Past", March3, "date_full", type: 4, players: [2, 1]);

        var game = Assert.Single(await RefreshAsync(steam));

        Assert.Equal("Songs of the Past", game.Title);
        Assert.Equal("Single-player, Multiplayer", game.Players);
    }

    [SqlFact]
    public async Task Refresh_RemovesReleasedAndUnwishedGames()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Out now", March3, "date_full");
        steam.Items[2] = Item(2, "Unwished", March3, "date_full");
        steam.Items[3] = Item(3, "Hidden by Steam for a moment", March3, "date_full");
        await RefreshAsync(steam);

        steam.Items[1] = Item(1, "Out now", March3, null, comingSoon: false);
        steam.Items.Remove(2);
        steam.Items[3] = new { appid = 3, success = 2 };

        Assert.Equal("Hidden by Steam for a moment", Assert.Single(await RefreshAsync(steam)).Title);
    }

    [SqlFact]
    public async Task Refresh_KeepsTheListWhenTheWishlistIsPrivate()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", March3, "date_full");
        await RefreshAsync(steam);

        steam.Items.Clear();

        Assert.Single(await RefreshAsync(steam));
    }

    [SqlFact]
    public async Task Refresh_DoesNothingWithoutAWishlistId()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", March3, "date_full");

        Assert.Empty(await RefreshAsync(steam, wishlistId: ""));
        Assert.Equal(0, steam.Requests);
    }

    [SqlTheory]
    [InlineData(null, "text_tba", March3, "date_full", "Suikoden is coming on March 3, 2027", "not known")]
    [InlineData(null, "text_tba", March3, "date_month", "Suikoden is coming in March 2027", "not known")]
    [InlineData(March3, "date_year", March3, "date_quarter", "Suikoden is coming in Q1 2027", "2027")]
    [InlineData(March3, "date_quarter", June1, "date_full", "Suikoden moved from Q1 2027 to June 1, 2027", "Q1 2027")]
    [InlineData(June1, "date_full", March3, "date_full", "Suikoden moved from June 1, 2027 to March 3, 2027", "June 1, 2027")]
    [InlineData(March3, "date_full", March3, "date_year", "Suikoden moved from March 3, 2027 to 2027", "March 3, 2027")]
    [InlineData(March3, "date_full", null, "text_tba", "Suikoden no longer has a release date", "March 3, 2027")]
    public async Task Refresh_ReportsANewDateOnce(
        long? oldDate, string oldDisplay, long? newDate, string newDisplay, string title, string before)
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", oldDate, oldDisplay);
        await RefreshAsync(steam);
        Assert.Empty(await StoriesAsync());

        steam.Items[1] = Item(1, "Suikoden", newDate, newDisplay);
        await RefreshAsync(steam);
        await RefreshAsync(steam);

        var story = Assert.Single(await StoriesAsync());
        Assert.Equal(title, story.Title);
        Assert.Equal($"The release date on Steam changed. Before, it was {before}.", story.Description);
        Assert.Equal("https://store.steampowered.com/app/1", story.OriginalUrl);
        Assert.Equal(1, story.SteamAppId);
    }

    [SqlFact]
    public async Task Refresh_ReportsEveryMoveEvenBackToAnOldDate()
    {
        var steam = new FakeSteam();
        foreach (var date in new[] { March3, June1, March3, June1 })
        {
            steam.Items[1] = Item(1, "Suikoden", date, "date_full");
            await RefreshAsync(steam);
        }

        Assert.Equal(3, (await StoriesAsync()).Count);
    }

    [SqlTheory]
    [InlineData(false, "Suikoden is out now")]
    [InlineData(true, "Suikoden is out in Early Access")]
    public async Task Refresh_ReportsAReleaseOnce(bool isEarlyAccess, string title)
    {
        var today = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", March3, "date_full");
        steam.Items[2] = Item(2, "Wishlisted after its release", today, null, comingSoon: false);
        await RefreshAsync(steam);

        steam.Items[1] = Item(1, "Suikoden", today, null, comingSoon: false, isEarlyAccess: isEarlyAccess);
        await RefreshAsync(steam);
        await RefreshAsync(steam);

        Assert.Equal(title, Assert.Single(await StoriesAsync()).Title);
    }

    [SqlFact]
    public async Task Refresh_IgnoresAnotherDayInTheSameQuarter()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", March3, "date_quarter");
        await RefreshAsync(steam);

        steam.Items[1] = Item(1, "Suikoden", March3 + 86400, "date_quarter");

        Assert.Null(Assert.Single(await RefreshAsync(steam)).ReleaseChangedAt);
        Assert.Empty(await StoriesAsync());
    }

    [SqlFact]
    public async Task Refresh_ReportsNoOldChangeWhenAGameIsShownAgain()
    {
        await SeedAsync(new UpcomingGame
        {
            SteamAppId = 1,
            Title = "Suikoden",
            ReleaseDate = new DateOnly(2027, 3, 3),
            ReleasePrecision = ReleasePrecision.Day,
            ReleaseChangedAt = DateTimeOffset.UtcNow.AddDays(-1)
        });
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Suikoden", March3, "date_full");

        await RefreshAsync(steam);

        Assert.Empty(await StoriesAsync());
    }

    [SqlFact]
    public async Task Refresh_ReportsNothingAboutHiddenGames()
    {
        await SeedAsync(new UpcomingGame { SteamAppId = 1, Title = "Astonishia Story", IsHidden = true });
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Astonishia Story", March3, "date_full");
        await RefreshAsync(steam);

        steam.Items[1] = Item(1, "Astonishia Story", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), null, comingSoon: false);
        await RefreshAsync(steam);

        Assert.Empty(await StoriesAsync());
    }

    private Task<List<NewsItem>> StoriesAsync() => QueryAsync(context => context.NewsItems.ToListAsync());

    private async Task<IReadOnlyList<UpcomingGameDto>> RefreshAsync(FakeSteam steam, string wishlistId = "76561190000000000")
    {
        IReadOnlyList<UpcomingGameDto> games = [];
        await RunAsync<IUpcomingGamesService>(
            new() { ["Steam:WishlistId"] = wishlistId },
            services => services.AddHttpClient<SteamStoreClient>().ConfigurePrimaryHttpMessageHandler(() => steam),
            async service =>
            {
                await service.RefreshAsync();
                games = await service.ListAsync();
            });
        return games;
    }

    private static object Item(int id, string name, long? date, string? display, bool comingSoon = true, int tag = 1, int type = 0, int[]? players = null, string? art = "abc/header.jpg", bool isEarlyAccess = false) => new
    {
        appid = id,
        success = 1,
        type,
        name,
        basic_info = new { short_description = "An adventure." },
        release = new { steam_release_date = date, is_coming_soon = comingSoon, coming_soon_display = display, is_early_access = isEarlyAccess },
        tags = new[] { new { tagid = tag, weight = 10 }, new { tagid = 2, weight = 5 } },
        categories = new { supported_player_categoryids = players ?? [2, 38] },
        assets = new { asset_url_format = "steam/apps/" + id + "/${FILENAME}?t=5", header = art },
        full_description_bbcode = "[p]Recruit seven heroes.[/p]"
    };

    private sealed class FakeSteam : HttpMessageHandler
    {
        public Dictionary<int, object> Items { get; } = [];
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var path = request.RequestUri!.AbsolutePath;
            object body = path.Contains("GetWishlist", StringComparison.Ordinal)
                ? new { response = Items.Count == 0 ? (object)new { } : new { items = Items.Keys.Select(id => new { appid = id }) } }
                : path.Contains("GetItems", StringComparison.Ordinal)
                    ? new { response = new { store_items = Items.Values } }
                    : new[] { new { tagid = 1, name = "JRPG" }, new { tagid = 2, name = "Turn-Based Combat" }, new { tagid = 3, name = "Strategy" } };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            });
        }

        // The factory disposes the handler between runs.
        protected override void Dispose(bool disposing)
        {
        }
    }
}
