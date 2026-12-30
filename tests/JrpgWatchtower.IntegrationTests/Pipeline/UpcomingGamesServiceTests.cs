using System.Net;
using System.Text;
using System.Text.Json;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Steam;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

public class UpcomingGamesServiceTests : PipelineTest
{
    // March 4, 2027 05:00 UTC, which is still March 3 on Steam.
    private const long March3 = 1804136400;

    [SqlFact]
    public async Task Refresh_SavesOnlyUnreleasedRpgs()
    {
        var steam = new FakeSteam();
        steam.Items[1] = Item(1, "Eternal Anima", March3, "date_full");
        steam.Items[2] = Item(2, "Stronghold", March3, "date_full", tag: 3);
        steam.Items[3] = Item(3, "Old RPG", March3, null, comingSoon: false);
        steam.Items[4] = Item(4, "Suikoden", null, "text_tba");

        var games = await RefreshAsync(steam);

        Assert.Equal(["Eternal Anima", "Suikoden"], games.Select(game => game.Title));
        Assert.Equal(new DateOnly(2027, 3, 3), games[0].ReleaseDate);
        Assert.Equal(ReleasePrecision.Day, games[0].ReleasePrecision);
        Assert.Equal(CombatStyle.TurnBased, games[0].Combat);
        Assert.Equal("Recruit seven heroes.", games[0].PartyQuote);
        Assert.Equal("Single-player, Online co-op", games[0].Players);
        Assert.Null(games[0].ReleaseChangedAt);
        Assert.Null(games[1].ReleaseDate);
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

    private static object Item(int id, string name, long? date, string? display, bool comingSoon = true, int tag = 1) => new
    {
        appid = id,
        success = 1,
        name,
        basic_info = new { short_description = "An adventure." },
        release = new { steam_release_date = date, is_coming_soon = comingSoon, coming_soon_display = display },
        tags = new[] { new { tagid = tag, weight = 10 }, new { tagid = 2, weight = 5 } },
        categories = new { supported_player_categoryids = new[] { 2, 38 } },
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
