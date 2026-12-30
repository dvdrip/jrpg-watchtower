using System.Net;
using System.Text;
using System.Text.Json;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Infrastructure.Steam;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

public class ReleasedGamesServiceTests : PipelineTest
{
    private const int Jrpg = 1;
    private const int TurnBased = 2;
    private const int Shooter = 3;
    private const int Hentai = 4;
    private const int Mmo = 5;

    private static readonly DateTimeOffset LongAgo = DateTimeOffset.UtcNow.AddYears(-3);
    private static readonly DateTimeOffset LastMonth = DateTimeOffset.UtcNow.AddDays(-30);

    [SqlFact]
    public async Task Refresh_PicksWellReviewedGamesLikeTheOnesOnTheWishlist()
    {
        var steam = Steam();
        steam.Search =
        [
            Item(10, "Suikoden", LongAgo, 94, 2000),
            Item(11, "New and good", LastMonth, 82, 150),
            Item(12, "Old and mixed", LongAgo, 82, 9000),
            Item(13, "Old with few reviews", LongAgo, 99, 40),
            Item(14, "Shooter", LongAgo, 95, 9000, Shooter),
            Item(15, "Adult", LongAgo, 95, 9000, Jrpg, TurnBased, Hentai),
            Item(16, "MMO", LongAgo, 95, 9000, Jrpg, TurnBased, Mmo)
        ];

        var games = await RefreshAsync(steam);

        Assert.Equal(["New and good", "Suikoden"], games.Select(game => game.Title).Order());
        var suikoden = games.Single(game => game.Title == "Suikoden");
        Assert.Equal((94, 2000, false, false), (suikoden.ReviewPercent, suikoden.ReviewCount, suikoden.IsRecent, suikoden.IsWishlisted));
        Assert.True(games.Single(game => game.Title == "New and good").IsRecent);
    }

    [SqlFact]
    public async Task Refresh_PutsTheClosestMatchFirst()
    {
        var steam = Steam();
        steam.Search =
        [
            Item(10, "Shares one tag", LongAgo, 95, 2000, Jrpg, Shooter),
            Item(11, "Shares both tags", LongAgo, 90, 2000)
        ];

        Assert.Equal("Shares both tags", (await RefreshAsync(steam))[0].Title);
    }

    [SqlFact]
    public async Task Refresh_SkipsReviewedAndWishlistedGames()
    {
        var steam = Steam();
        steam.Reviews = [(20, true), (21, false)];
        steam.Search =
        [
            Item(1, "On the wishlist", LongAgo, 95, 2000),
            Item(20, "Liked", LongAgo, 95, 2000),
            Item(21, "Disliked", LongAgo, 95, 2000),
            Item(22, "Not played", LongAgo, 95, 2000)
        ];

        Assert.Equal("Not played", Assert.Single(await RefreshAsync(steam)).Title);
    }

    [SqlFact]
    public async Task Refresh_SkipsOwnedGamesWhenThereIsAKey()
    {
        var steam = Steam();
        steam.Search = [Item(30, "Owned", LongAgo, 95, 2000), Item(31, "Not owned", LongAgo, 95, 2000)];
        Assert.Equal(2, (await RefreshAsync(steam)).Count);

        steam.Owned = [30];

        Assert.Equal("Not owned", Assert.Single(await RefreshAsync(steam, "test-key")).Title);
        Assert.Equal("test-key", steam.ReceivedKey);
        Assert.DoesNotContain(steam.Urls, url => url.Contains("test-key", StringComparison.Ordinal));
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Refresh_ChangesNothingWhenSteamHidesTheLibrary(bool refusesKey)
    {
        var steam = Steam();
        steam.Search = [Item(31, "Not owned", LongAgo, 95, 2000)];

        steam.RefusesKey = refusesKey;

        Assert.Empty(await RefreshAsync(steam, "test-key"));
    }

    [SqlFact]
    public async Task Refresh_LearnsFromLikedReviewsWhenTheWishlistIsEmpty()
    {
        var steam = Steam();
        steam.Wishlist = [];
        steam.Reviews = [(20, true)];
        steam.Search = [Item(20, "Liked", LongAgo, 95, 2000), Item(22, "Not played", LongAgo, 95, 2000)];

        Assert.Equal("Not played", Assert.Single(await RefreshAsync(steam)).Title);
    }

    [SqlFact]
    public async Task Refresh_KeepsHiddenPicksHiddenAndDropsOldOnes()
    {
        await SeedAsync(
            new UpcomingGame { SteamAppId = 10, Title = "Hidden pick", IsReleased = true, ReleaseDate = new(2020, 1, 1), Match = 1, IsHidden = true },
            new UpcomingGame { SteamAppId = 11, Title = "No longer picked", IsReleased = true, ReleaseDate = new(2020, 1, 1), Match = 1 },
            new UpcomingGame { SteamAppId = 12, Title = "Upcoming" });
        var steam = Steam();
        steam.Search = [Item(10, "Hidden pick", LongAgo, 95, 2000), Item(13, "Fresh pick", LongAgo, 95, 2000)];

        var games = await RefreshAsync(steam);

        Assert.Equal(["Fresh pick", "Hidden pick"], games.Select(game => game.Title).Order());
        Assert.True(games.Single(game => game.Title == "Hidden pick").IsHidden);
        await RunAsync<IUpcomingGamesService>([], _ => { }, async service =>
            Assert.Equal("Upcoming", Assert.Single(await service.ListAsync()).Title));
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HiddenGame_StaysHiddenAfterLeavingTheWishlist(bool startsAsPick)
    {
        await SeedAsync(new UpcomingGame
        {
            SteamAppId = 10,
            Title = "Hidden",
            IsReleased = true,
            ReleaseDate = new(2020, 1, 1),
            Match = startsAsPick ? 1 : null,
            IsHidden = true
        });
        var steam = Steam();
        var hidden = Item(10, "Hidden", LongAgo, 95, 2000);
        steam.Search = [hidden];
        steam.Wishlist.Add(hidden);
        await RefreshWishlistAsync(steam);
        await RefreshAsync(steam);

        steam.Wishlist.Remove(hidden);
        await RefreshWishlistAsync(steam);

        var game = Assert.Single(await RefreshAsync(steam));
        Assert.Equal(("Hidden", true), (game.Title, game.IsHidden));
    }

    [SqlFact]
    public async Task Refresh_ChangesNothingWhenTheProfileIsPrivate()
    {
        var steam = Steam();
        steam.Search = [Item(10, "Suikoden", LongAgo, 94, 2000)];
        steam.IsPrivate = true;

        Assert.Empty(await RefreshAsync(steam));
    }

    [SqlFact]
    public async Task Refresh_KeepsOldPicksWhenOneSearchIsEmpty()
    {
        var steam = Steam();
        steam.Search = [Item(10, "Suikoden", LongAgo, 94, 2000)];
        await RefreshAsync(steam);

        steam.Search = [Item(11, "Wild Arms", LongAgo, 94, 2000)];
        steam.EmptySearchTag = TurnBased;

        Assert.Equal(["Suikoden", "Wild Arms"], (await RefreshAsync(steam)).Select(game => game.Title).Order());
    }

    [SqlFact]
    public async Task Refresh_IgnoresAnImpossibleDate()
    {
        var steam = Steam();
        steam.Search = [Item(10, "Suikoden", LongAgo, 94, 2000), Item(11, "Broken", null, 94, 2000)];

        Assert.Equal("Suikoden", Assert.Single(await RefreshAsync(steam)).Title);
    }

    [SqlFact]
    public async Task Refresh_KeepsTheListWhenSteamFindsNothing()
    {
        var steam = Steam();
        steam.Search = [Item(10, "Suikoden", LongAgo, 94, 2000)];
        await RefreshAsync(steam);

        steam.Search = [];

        Assert.Single(await RefreshAsync(steam));
    }

    [SqlFact]
    public async Task WishlistRefresh_MovesAReleasedGameAndLeavesPicksAlone()
    {
        await SeedAsync(
            new UpcomingGame { SteamAppId = 1, Title = "On the wishlist", ReleaseDate = new(2020, 1, 1), IsHidden = true },
            new UpcomingGame { SteamAppId = 30, Title = "A pick", IsReleased = true, ReleaseDate = new(2020, 1, 1), Match = 1, UpdatedAt = LongAgo });
        var steam = Steam(LastMonth);
        steam.Search = [];

        await RunAsync<IUpcomingGamesService>(Settings, Use(steam), async service =>
        {
            await service.RefreshAsync();
            Assert.Empty(await service.ListAsync());
        });

        IReadOnlyList<ReleasedGameDto> games = [];
        await RunAsync<IReleasedGamesService>([], _ => { }, async service => games = await service.ListAsync());
        Assert.Equal(["On the wishlist", "A pick"], games.Select(game => game.Title));
        Assert.True(games[0] is { IsWishlisted: true, IsRecent: true, IsHidden: true });
    }

    private static Dictionary<string, string?> Settings => new() { ["Steam:WishlistId"] = "76561190000000000" };

    private static Action<IServiceCollection> Use(FakeSteam steam) => services =>
        services.AddHttpClient<SteamStoreClient>().ConfigurePrimaryHttpMessageHandler(() => steam);

    private async Task<IReadOnlyList<ReleasedGameDto>> RefreshAsync(FakeSteam steam, string? apiKey = null)
    {
        IReadOnlyList<ReleasedGameDto> games = [];
        var settings = Settings;
        settings["Steam:ApiKey"] = apiKey;
        await RunAsync<IReleasedGamesService>(settings, Use(steam), async service =>
        {
            await service.RefreshAsync();
            games = await service.ListAsync();
        });
        return games;
    }

    private Task RefreshWishlistAsync(FakeSteam steam) =>
        RunAsync<IUpcomingGamesService>(Settings, Use(steam), service => service.RefreshAsync());

    private static FakeSteam Steam(DateTimeOffset? wishlistReleased = null) =>
        new() { Wishlist = [Item(1, "On the wishlist", wishlistReleased ?? LongAgo, 95, 2000)] };

    private static StoreItem Item(int id, string name, DateTimeOffset? released, int percent, int reviews, params int[] tags) =>
        new(id, new
        {
            appid = id,
            success = 1,
            name,
            basic_info = new { short_description = "An adventure." },
            release = new { steam_release_date = released?.ToUnixTimeSeconds() ?? long.MaxValue },
            reviews = new { summary_filtered = new { review_count = reviews, percent_positive = percent } },
            tags = (tags.Length == 0 ? [Jrpg, TurnBased] : tags).Select(tag => new { tagid = tag }),
            categories = new { supported_player_categoryids = new[] { 2 } }
        });

    private sealed record StoreItem(int Id, object Body);

    private sealed class FakeSteam : HttpMessageHandler
    {
        public List<StoreItem> Wishlist { get; set; } = [];
        public List<StoreItem> Search { get; set; } = [];
        public List<(int Id, bool Liked)> Reviews { get; set; } = [];
        public bool IsPrivate { get; set; }
        public List<int>? Owned { get; set; }
        public bool RefusesKey { get; set; }
        public string? ReceivedKey { get; private set; }
        public List<string> Urls { get; } = [];
        public int? EmptySearchTag { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri);
            Urls.Add(url);
            if (request.Headers.TryGetValues("x-webapi-key", out var keys))
            {
                ReceivedKey = keys.Single();
            }

            var text = request.RequestUri.AbsolutePath switch
            {
                var path when path.Contains("GetOwnedGames", StringComparison.Ordinal) => Owned is null
                    ? "{\"response\":{}}"
                    : Json(new { response = new { game_count = Owned.Count, games = Owned.Select(id => new { appid = id }) } }),
                var path when IsPrivate && path.Contains("/recommended", StringComparison.Ordinal) =>
                    "<div class=\"profile_private_info\"></div>",
                var path when path.Contains("/recommended", StringComparison.Ordinal) => string.Concat(Reviews.Select(review =>
                    $"<div data-panel=\"x\" class=\"review_box\"><a href=\"https://steamcommunity.com/app/{review.Id}\"><img src=\"icon_thumbs{(review.Liked ? "Up" : "Down")}.png\"></a></div>")),
                var path when path.Contains("GetWishlist", StringComparison.Ordinal) =>
                    Json(new { response = new { items = Wishlist.Select(item => new { appid = item.Id }) } }),
                var path when path.Contains("GetItems", StringComparison.Ordinal) => Json(new
                {
                    response = new
                    {
                        store_items = Wishlist.Concat(Search).DistinctBy(item => item.Id)
                            .Where(item => url.Contains($"{{\"appid\":{item.Id}}}", StringComparison.Ordinal))
                            .Select(item => item.Body)
                    }
                }),
                var path when path.Contains("IStoreQueryService", StringComparison.Ordinal) =>
                    Json(new
                    {
                        response = new
                        {
                            store_items = (url.Contains($"\"tagids\":[\"{EmptySearchTag}\"]", StringComparison.Ordinal) ? [] : Search)
                                .Select(item => item.Body)
                        }
                    }),
                _ => Json(new[]
                {
                    new { tagid = Jrpg, name = "JRPG" }, new { tagid = TurnBased, name = "Turn-Based Combat" },
                    new { tagid = Shooter, name = "Shooter" }, new { tagid = Hentai, name = "Hentai" },
                    new { tagid = Mmo, name = "Massively Multiplayer" }
                })
            };
            var status = RefusesKey && ReceivedKey is not null ? HttpStatusCode.Unauthorized : HttpStatusCode.OK;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(text, Encoding.UTF8, "application/json")
            });
        }

        private static string Json(object body) => JsonSerializer.Serialize(body);

        // The factory disposes the handler between runs.
        protected override void Dispose(bool disposing)
        {
        }
    }
}
