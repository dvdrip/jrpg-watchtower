using System.Net;
using System.Text.Json;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.IntegrationTests;

public class NewsApiTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    private const string Url = "/api/news";

    private static readonly string[] ListProperties =
    [
        "id", "title", "originalUrl", "publishedAt", "discoveredAt", "category", "relevanceScore",
        "verificationStatus", "processingStatus", "sourceNames"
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
    [InlineData("processingStatus=Failed", "Failed one")]
    [InlineData("processingStatus=failed&verificationStatus=", "Failed one")]
    [InlineData("verificationStatus=Verified", "100% [real]")]
    [InlineData("search=REMAKE", "Dragon Remake")]
    [InlineData("search=%25", "100% [real]")]
    [InlineData("search=%5Breal%5D", "100% [real]")]
    [InlineData("search=remake&processingStatus=Failed", null)]
    public async Task List_AppliesFilters(string filter, string? expected)
    {
        var failed = News("Failed one");
        failed.ProcessingStatus = ProcessingStatus.Failed;
        var verified = News("100% [real]");
        verified.VerificationStatus = VerificationStatus.Verified;
        await Fixture.SeedAsync(failed, verified, News("Dragon Remake"));

        var page = await GetAsync($"{Url}?{filter}");

        string[] titles = expected is null ? [] : [expected];
        Assert.Equal(titles, Strings(page.GetProperty("items"), "title"));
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
    public async Task List_PagesAndFiltersWatchlistNews()
    {
        var failed = News("Ys 2", Now.AddHours(2));
        failed.ProcessingStatus = ProcessingStatus.Failed;
        await Fixture.SeedAsync(
            new WatchlistEntry { Game = new Game { Title = "Ys" } },
            News("Ys 1", Now.AddHours(1)),
            failed,
            News("Ys 3", Now.AddHours(3)),
            News("Other", Now.AddHours(4)));

        var first = await GetAsync($"{Url}?watchlistOnly=true&pageSize=2");
        var second = await GetAsync($"{Url}?watchlistOnly=true&pageSize=2&page=2");
        var beyond = await GetAsync($"{Url}?watchlistOnly=true&pageSize=100&page={int.MaxValue}");
        var filtered = await GetAsync($"{Url}?watchlistOnly=true&search=2&processingStatus=Failed");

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
    [InlineData("processingStatus=1")]
    [InlineData("processingStatus=Nope")]
    [InlineData("processingStatus=Failed,Ignored")]
    [InlineData("verificationStatus=99")]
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
        item.Category = NewsCategory.DLC;
        item.Sources =
        [
            new() { NewsSource = Source("Atlus"), SourceUrl = "https://b.example", SourceTitle = "Post", IsPrimarySource = true }
        ];
        var article = new Article { NewsItem = item, Title = "Article", BodyMarkdown = "Body", WritingModel = "model" };
        var report = new ResearchReport
        {
            NewsItem = item,
            Summary = "Summary",
            ClaimsJson = JsonSerializer.Serialize<IReadOnlyCollection<ResearchClaimDto>>(
                [new("It is real", true, ["https://b.example"])]),
            SupportingSourcesJson = JsonSerializer.Serialize<IReadOnlyCollection<ResearchSourceDto>>(
                [new("https://b.example", "Post", Now)]),
            ConfidenceScore = 90,
            VerificationStatus = VerificationStatus.Verified,
            ResearchCompletedAt = Now
        };
        await Fixture.SeedAsync(
            article,
            report,
            new ProcessingJob { NewsItem = item, JobType = ProcessingJobType.Classification, StartedAt = Now },
            new ProcessingJob { NewsItem = item, JobType = ProcessingJobType.Publication, StartedAt = Now.AddHours(1) },
            new ProcessingJob { JobType = ProcessingJobType.Discovery, StartedAt = Now });

        var detail = await GetAsync($"{Url}/{item.Id}");

        Assert.Equal(
            Sorted([.. ListProperties, "description", "sources", "research", "articleId", "jobs"]),
            PropertyNames(detail));
        Assert.Equal("Text", detail.GetProperty("description").GetString());
        Assert.Equal("DLC", detail.GetProperty("category").GetString());
        Assert.Equal(article.Id, detail.GetProperty("articleId").GetGuid());
        Assert.Equal(["Publication", "Classification"], Strings(detail.GetProperty("jobs"), "jobType"));
        AssertJson(
            """[{"name":"Atlus","url":"https://b.example","title":"Post","isPrimarySource":true,"isIndependentConfirmation":false}]""",
            detail.GetProperty("sources"));
        AssertJson(
            """
            {"summary":"Summary","claims":[{"statement":"It is real","isConfirmed":true,"supportingSourceUrls":["https://b.example"]}],
             "sources":[{"title":"Post","url":"https://b.example"}],"confidenceScore":90,"verificationStatus":"Verified",
             "completedAt":"2026-12-01T12:00:00+00:00"}
            """,
            detail.GetProperty("research"));
    }

    [Fact]
    public async Task Get_ReturnsNullsWithoutResearchOrArticle()
    {
        var item = News("Story");
        await Fixture.SeedAsync(item);

        var detail = await GetAsync($"{Url}/{item.Id}");

        Assert.Equal(JsonValueKind.Null, detail.GetProperty("research").ValueKind);
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("articleId").ValueKind);
        Assert.Empty(detail.GetProperty("jobs").EnumerateArray());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("""{"Text":"object"}""")]
    [InlineData("""[{"Text":5,"Url":5}]""")]
    public async Task Get_ReturnsEmptyListsForUnusableResearchJson(string json)
    {
        var item = News("Story");
        await Fixture.SeedAsync(new ResearchReport
        {
            NewsItem = item,
            Summary = "Summary",
            ClaimsJson = json,
            SupportingSourcesJson = json
        });

        var research = (await GetAsync($"{Url}/{item.Id}")).GetProperty("research");

        Assert.Equal("Summary", research.GetProperty("summary").GetString());
        Assert.Empty(research.GetProperty("claims").EnumerateArray());
        Assert.Empty(research.GetProperty("sources").EnumerateArray());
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
