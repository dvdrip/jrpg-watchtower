using System.Net;
using System.Text.Json;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;

namespace JrpgWatchtower.IntegrationTests;

public class PublishingApiTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    private static readonly string[] ArticleProperties =
    [
        "id", "newsItemId", "title", "subtitle", "status", "writingModel", "generatedAt", "latestPublication"
    ];

    [Fact]
    public async Task ListArticles_OrdersNewestFirstAndFiltersByStatus()
    {
        await Fixture.SeedAsync(
            Article("Old", Now, ArticleStatus.Published),
            Article("New", Now.AddHours(2)),
            Article("Middle", Now.AddHours(1)));

        var all = await GetAsync("/api/articles");
        var drafts = await GetAsync("/api/articles?status=Draft&page=2&pageSize=1");

        Assert.Equal(["New", "Middle", "Old"], Strings(all.GetProperty("items"), "title"));
        Assert.Equal(Sorted(ArticleProperties), PropertyNames(all.GetProperty("items")[0]));
        Assert.Equal(JsonValueKind.Null, all.GetProperty("items")[0].GetProperty("latestPublication").ValueKind);
        Assert.Equal(["Middle"], Strings(drafts.GetProperty("items"), "title"));
        Assert.Equal(2, drafts.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData(PublicationStatus.Published)]
    [InlineData(PublicationStatus.Failed)]
    public async Task Articles_ReportLatestPublication(PublicationStatus latest)
    {
        var article = Article("Story", Now);
        article.Publications =
        [
            new() { Status = PublicationStatus.Publishing },
            new()
            {
                Status = latest,
                PublishedAt = latest == PublicationStatus.Published ? Now : null,
                ExternalUrl = "https://post.example",
                LastError = "error"
            }
        ];
        await Fixture.SeedAsync(article);

        var listed = (await GetAsync("/api/articles")).GetProperty("items")[0].GetProperty("latestPublication");
        var detail = await GetAsync($"/api/articles/{article.Id}");

        Assert.Equal(
            Sorted("id", "articleId", "articleTitle", "platform", "status", "externalUrl", "publishedAt", "lastError"),
            PropertyNames(listed));
        Assert.Equal(latest.ToString(), listed.GetProperty("status").GetString());
        Assert.Equal("Story", listed.GetProperty("articleTitle").GetString());
        Assert.Equal("Substack", listed.GetProperty("platform").GetString());
        Assert.Equal(listed.GetRawText(), detail.GetProperty("latestPublication").GetRawText());
        Assert.Equal([latest.ToString(), "Publishing"], Strings(detail.GetProperty("publications"), "status"));
        Assert.Equal("Body", detail.GetProperty("bodyMarkdown").GetString());
        Assert.Equal(Sorted([.. ArticleProperties, "bodyMarkdown", "publications"]), PropertyNames(detail));
    }

    [Fact]
    public async Task GetArticle_ReturnsNotFoundForUnknownArticle() =>
        await AssertProblemAsync(await Client.GetAsync($"/api/articles/{Guid.NewGuid()}"), HttpStatusCode.NotFound);

    [Fact]
    public async Task ListPublications_PagesAndFiltersByStatus()
    {
        var old = Article("Old", Now);
        old.Publications = [new() { Status = PublicationStatus.Published, PublishedAt = Now }];
        var recent = Article("Recent", Now.AddHours(1));
        recent.Publications = [new() { Status = PublicationStatus.Failed, LastError = "Login expired" }];
        await Fixture.SeedAsync(old, recent);

        var all = await GetAsync("/api/publications");
        var failed = await GetAsync("/api/publications?status=Failed");
        var second = await GetAsync("/api/publications?page=2&pageSize=1");

        Assert.Equal(["Recent", "Old"], Strings(all.GetProperty("items"), "articleTitle"));
        Assert.Equal(["Login expired"], Strings(failed.GetProperty("items"), "lastError"));
        Assert.Equal(["Old"], Strings(second.GetProperty("items"), "articleTitle"));
    }

    [Fact]
    public async Task ListJobs_OrdersNewestFirstAndFilters()
    {
        var item = News("Story");
        await Fixture.SeedAsync(
            new ProcessingJob { JobType = ProcessingJobType.Discovery, ErrorMessage = "not started" },
            new ProcessingJob
            {
                NewsItem = item,
                JobType = ProcessingJobType.Research,
                Status = ProcessingJobStatus.Failed,
                StartedAt = Now,
                ErrorMessage = "older"
            },
            new ProcessingJob
            {
                JobType = ProcessingJobType.Research,
                Status = ProcessingJobStatus.Succeeded,
                StartedAt = Now.AddHours(1),
                ErrorMessage = "newer"
            });

        var all = (await GetAsync("/api/jobs")).GetProperty("items");
        var filtered = (await GetAsync("/api/jobs?jobType=Research&status=Failed")).GetProperty("items");

        Assert.Equal(["newer", "older", "not started"], Strings(all, "errorMessage"));
        Assert.Equal(["older"], Strings(filtered, "errorMessage"));
        Assert.Equal("Story", filtered[0].GetProperty("newsItemTitle").GetString());
        Assert.Equal(item.Id, filtered[0].GetProperty("newsItemId").GetGuid());
        Assert.Equal(
            Sorted("id", "newsItemId", "newsItemTitle", "jobType", "status", "startedAt", "completedAt", "errorMessage"),
            PropertyNames(filtered[0]));
    }

    [Theory]
    [InlineData("/api/articles?status=0")]
    [InlineData("/api/articles?pageSize=101")]
    [InlineData("/api/publications?status=Nope")]
    [InlineData("/api/publications?page=0")]
    [InlineData("/api/jobs?jobType=2")]
    [InlineData("/api/jobs?status=Nope")]
    [InlineData("/api/jobs?page=0")]
    public async Task Lists_RejectInvalidQueries(string url) => await AssertInvalidAsync(await Client.GetAsync(url));

    private static Article Article(string title, DateTimeOffset generatedAt, ArticleStatus status = ArticleStatus.Draft) => new()
    {
        NewsItem = News(title),
        Title = title,
        BodyMarkdown = "Body",
        WritingModel = "model",
        GeneratedAt = generatedAt,
        Status = status
    };
}
