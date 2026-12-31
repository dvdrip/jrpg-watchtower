using System.Net;
using System.Text.Json;
using TavernBoard.Core.Entities;

namespace TavernBoard.IntegrationTests;

public class NewsApiTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    private const string Url = "/api/news";

    private static readonly string[] ListProperties =
    [
        "id", "title", "originalUrl", "publishedAt", "discoveredAt", "sourceNames"
    ];

    [Fact]
    public async Task List_PagesNewestFirst()
    {
        await Fixture.SeedAsync(Enumerable.Range(1, 5).Select(i => News($"Story {i}", Now.AddHours(i))).ToArray<object>());

        var first = await GetAsync($"{Url}?pageSize=2");
        var last = await GetAsync($"{Url}?page=3&pageSize=2");
        var beyond = await GetAsync($"{Url}?page={int.MaxValue}&pageSize=100");

        Assert.Equal(["Story 5", "Story 4"], Strings(first.GetProperty("items"), "title"));
        Assert.Equal(Sorted("items", "page", "pageSize", "totalCount"), PropertyNames(first));
        Assert.Equal(5, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(["Story 1"], Strings(last.GetProperty("items"), "title"));
        Assert.Equal(3, last.GetProperty("page").GetInt32());
        Assert.Equal(2, last.GetProperty("pageSize").GetInt32());
        Assert.Empty(beyond.GetProperty("items").EnumerateArray());
        Assert.Equal(5, beyond.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task List_SortsByPublishDateUnlessItIsMissingOrInTheFuture()
    {
        var old = News("Old", Now.AddHours(3));
        old.PublishedAt = Now.AddDays(-5);
        var recent = News("Recent", Now.AddHours(3));
        recent.PublishedAt = Now.AddHours(1);
        var undated = News("Undated", Now.AddHours(2));
        var future = News("Future", Now);
        future.PublishedAt = Now.AddDays(30);
        await Fixture.SeedAsync(old, recent, undated, future);

        var page = await GetAsync(Url);

        Assert.Equal(["Undated", "Recent", "Future", "Old"], Strings(page.GetProperty("items"), "title"));
    }

    [Fact]
    public async Task List_DefaultsToFirstTwenty()
    {
        var page = await GetAsync(Url);

        Assert.Equal(1, page.GetProperty("page").GetInt32());
        Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("search=", "100% [real]", "Dragon Remake")]
    [InlineData("search=REMAKE", "Dragon Remake")]
    [InlineData("search=%25", "100% [real]")]
    [InlineData("search=%5Breal%5D", "100% [real]")]
    [InlineData("search=nothing")]
    public async Task List_FiltersByTitle(string filter, params string[] titles)
    {
        await Fixture.SeedAsync(News("100% [real]"), News("Dragon Remake"));

        var page = await GetAsync($"{Url}?{filter}");

        Assert.Equal(titles, Sorted(Strings(page.GetProperty("items"), "title")));
        Assert.Equal(titles.Length, page.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task List_CanShowOnlyWatchlistNews()
    {
        var fromGameFeed = News("Hotfix #36 Now Live!");
        fromGameFeed.Sources = [new() { NewsSource = Source("Baldur's Gate 3 (Steam)"), SourceUrl = "https://a.example" }];
        await Fixture.SeedAsync(
            new WatchlistEntry { Game = new Game { Title = "Baldur's Gate 3" } },
            new WatchlistEntry
            {
                Franchise = new Franchise { Name = "Final Fantasy" },
                Aliases = [new() { Alias = "FF" }],
                ExcludedTopics = [new() { Topic = "mobile" }]
            },
            new WatchlistEntry { Game = new Game { Title = "100%_[x]" } },
            new WatchlistEntry { Game = new Game { Title = "Wizardry" }, IsActive = false },
            fromGameFeed,
            News("BALDUR’S GATE 3: new patch"),
            News("New final fantasy announced"),
            News("(FF) sale"),
            News("Final Fantasy mobile game shuts down"),
            News("Final Fantasy automobile revealed"),
            News("Special offer on staff picks"),
            News("100%_[x] review"),
            News("1000 xx review"),
            News("Wizardry returns"));

        var watched = await GetAsync($"{Url}?watchlistOnly=true");
        var everything = await GetAsync($"{Url}?watchlistOnly=false");

        Assert.Equal(
            Sorted(
                "Hotfix #36 Now Live!", "BALDUR’S GATE 3: new patch", "New final fantasy announced", "(FF) sale",
                "Final Fantasy automobile revealed", "100%_[x] review"),
            Sorted([.. Strings(watched.GetProperty("items"), "title")]));
        Assert.Equal(6, watched.GetProperty("totalCount").GetInt32());
        Assert.Equal(10, everything.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task ReleaseNews_CountsAsMyGamesAndNamesSteam()
    {
        var item = News("Suikoden is out now");
        item.SteamAppId = 1;
        await Fixture.SeedAsync(item, News("Other"));

        var listed = Assert.Single((await GetAsync($"{Url}?watchlistOnly=true")).GetProperty("items").EnumerateArray());
        var detail = await GetAsync($"{Url}/{item.Id}");

        Assert.Equal("Suikoden is out now", listed.GetProperty("title").GetString());
        Assert.Equal(Sorted(ListProperties), PropertyNames(listed));
        Assert.Equal(["Steam release dates"], Strings(listed.GetProperty("sourceNames")));
        Assert.Equal(["Steam release dates"], Strings(detail.GetProperty("sourceNames")));
        Assert.Empty(detail.GetProperty("sources").EnumerateArray());
    }

    [Fact]
    public async Task List_PagesAndFiltersWatchlistNews()
    {
        await Fixture.SeedAsync(
            new WatchlistEntry { Game = new Game { Title = "Ys" } },
            News("Ys 1", Now.AddHours(1)),
            News("Ys 2", Now.AddHours(2)),
            News("Ys 3", Now.AddHours(3)),
            News("Other", Now.AddHours(4)));

        var first = await GetAsync($"{Url}?watchlistOnly=true&pageSize=2");
        var second = await GetAsync($"{Url}?watchlistOnly=true&pageSize=2&page=2");
        var beyond = await GetAsync($"{Url}?watchlistOnly=true&pageSize=100&page={int.MaxValue}");
        var filtered = await GetAsync($"{Url}?watchlistOnly=true&search=2");

        Assert.Equal(["Ys 3", "Ys 2"], Strings(first.GetProperty("items"), "title"));
        Assert.Equal(3, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(["Ys 1"], Strings(second.GetProperty("items"), "title"));
        Assert.Empty(beyond.GetProperty("items").EnumerateArray());
        Assert.Equal(3, beyond.GetProperty("totalCount").GetInt32());
        Assert.Equal(["Ys 2"], Strings(filtered.GetProperty("items"), "title"));
    }

    [Fact]
    public async Task List_ShowsNoWatchlistNewsWhenTheWatchlistIsEmpty()
    {
        await Fixture.SeedAsync(News("Story"));

        var page = await GetAsync($"{Url}?watchlistOnly=true");

        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("watchlistOnly=maybe")]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=abc")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task List_RejectsInvalidQueries(string query) =>
        await AssertInvalidAsync(await Client.GetAsync($"{Url}?{query}"));

    [Theory]
    [InlineData('%')]
    [InlineData('[')]
    [InlineData('_')]
    [InlineData('\\')]
    [InlineData('a')]
    public async Task List_SearchesUpToFiveHundredCharacters(char character)
    {
        var title = new string(character, 500);
        await Fixture.SeedAsync(News(title), News("Other"));

        var page = await GetAsync($"{Url}?search={Uri.EscapeDataString(title)}");

        Assert.Equal([title], Strings(page.GetProperty("items"), "title"));
    }

    [Theory]
    [InlineData('a', 501)]
    [InlineData('a', 3999)]
    [InlineData('%', 2001)]
    public async Task List_RejectsLongerSearches(char character, int length) =>
        await AssertInvalidAsync(
            await Client.GetAsync($"{Url}?search={Uri.EscapeDataString(new string(character, length))}"));

    [Fact]
    public async Task List_ReturnsDistinctSourceNames()
    {
        var item = News("Story");
        var gematsu = Source("Gematsu");
        item.Sources =
        [
            new() { NewsSource = gematsu, SourceUrl = "https://a.example/1" },
            new() { NewsSource = gematsu, SourceUrl = "https://a.example/2" },
            new() { NewsSource = Source("Atlus"), SourceUrl = "https://b.example" }
        ];
        await Fixture.SeedAsync(item);

        var listed = (await GetAsync(Url)).GetProperty("items")[0];

        Assert.Equal(Sorted(ListProperties), PropertyNames(listed));
        Assert.Equal(["Atlus", "Gematsu"], Strings(listed.GetProperty("sourceNames")));
    }

    [Fact]
    public async Task Get_ReturnsFullDetail()
    {
        var item = News("Story");
        item.Description = "Text";
        item.Sources =
        [
            new() { NewsSource = Source("Atlus"), SourceUrl = "https://b.example", SourceTitle = "Post", IsPrimarySource = true }
        ];
        await Fixture.SeedAsync(item);

        var detail = await GetAsync($"{Url}/{item.Id}");

        Assert.Equal(
            Sorted([.. ListProperties, "description", "sources"]),
            PropertyNames(detail));
        Assert.Equal("Text", detail.GetProperty("description").GetString());
        AssertJson(
            """[{"name":"Atlus","url":"https://b.example","title":"Post","isPrimarySource":true,"isIndependentConfirmation":false}]""",
            detail.GetProperty("sources"));
    }

    [Fact]
    public async Task Get_ReturnsNotFoundForUnknownItem()
    {
        await AssertProblemAsync(await Client.GetAsync($"{Url}/{Guid.NewGuid()}"), HttpStatusCode.NotFound);
        await AssertProblemAsync(await Client.GetAsync($"{Url}/not-a-guid"), HttpStatusCode.NotFound);
    }

    private static void AssertJson(string expected, JsonElement actual) =>
        Assert.True(
            JsonElement.DeepEquals(JsonSerializer.Deserialize<JsonElement>(expected), actual),
            $"Unexpected JSON: {actual}");
}
