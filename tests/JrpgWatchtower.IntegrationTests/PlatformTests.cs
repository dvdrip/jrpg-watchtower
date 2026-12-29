using System.Net;
using System.Text;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests;

public class PlatformTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/unknown")]
    public async Task Responses_CannotBeFramed(string path)
    {
        using var response = await Client.GetAsync(path);

        Assert.Equal("frame-ancestors 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task Summary_CountsEverythingAndIncludesEmptyStatuses()
    {
        var recent = News("Recent", DateTimeOffset.UtcNow.AddHours(-1));
        recent.ProcessingStatus = ProcessingStatus.Published;
        recent.VerificationStatus = VerificationStatus.Verified;
        var old = News("Old", DateTimeOffset.UtcNow.AddHours(-30));
        var inactive = Source("Inactive");
        inactive.IsActive = false;
        inactive.LastCheckedAt = Now;
        var active = Source("Active");
        active.LastCheckedAt = Now.AddHours(-1);
        await Fixture.SeedAsync(
            recent,
            old,
            active,
            inactive,
            new WatchlistEntry { Game = new Game { Title = "A" } },
            new WatchlistEntry { Game = new Game { Title = "B" }, IsActive = false },
            new Article
            {
                NewsItem = recent,
                Title = "Article",
                BodyMarkdown = "Body",
                Publications = [new() { Status = PublicationStatus.Failed }]
            });
        await Fixture.SeedAsync(Enumerable.Range(1, 6)
            .Select(i => new ProcessingJob
            {
                Status = ProcessingJobStatus.Failed,
                StartedAt = Now.AddHours(i),
                ErrorMessage = $"error {i}"
            })
            .Append(new ProcessingJob { Status = ProcessingJobStatus.Succeeded, StartedAt = Now.AddDays(1) })
            .ToArray<object>());

        var summary = await GetAsync("/api/dashboard/summary");

        Assert.Equal(
            Sorted(
                "activeWatchlistEntries", "activeSources", "totalNewsItems", "discoveredLast24Hours",
                "newsByProcessingStatus", "newsByVerificationStatus", "articlesByStatus", "publicationsByStatus",
                "lastSourceCheckAt", "recentFailures"),
            PropertyNames(summary));
        Assert.Equal(1, summary.GetProperty("activeWatchlistEntries").GetInt32());
        Assert.Equal(1, summary.GetProperty("activeSources").GetInt32());
        Assert.Equal(2, summary.GetProperty("totalNewsItems").GetInt32());
        Assert.Equal(1, summary.GetProperty("discoveredLast24Hours").GetInt32());
        Assert.Equal(Now, summary.GetProperty("lastSourceCheckAt").GetDateTimeOffset());
        Assert.Equal(
            ["error 6", "error 5", "error 4", "error 3", "error 2"],
            Strings(summary.GetProperty("recentFailures"), "errorMessage"));

        AssertCounts("newsByProcessingStatus", ProcessingStatus.Published, ProcessingStatus.Discovered);
        AssertCounts("newsByVerificationStatus", VerificationStatus.Verified, VerificationStatus.Pending);
        AssertCounts("articlesByStatus", ArticleStatus.Draft);
        AssertCounts("publicationsByStatus", PublicationStatus.Failed);

        void AssertCounts<T>(string property, params T[] present) where T : struct, Enum =>
            Assert.Equal(
                Enum.GetValues<T>().ToDictionary(status => status.ToString(), status => present.Contains(status) ? 1 : 0),
                summary.GetProperty(property).EnumerateObject().ToDictionary(count => count.Name, count => count.Value.GetInt32()));
    }

    [Fact]
    public async Task Summary_WorksOnEmptyDatabase()
    {
        var summary = await GetAsync("/api/dashboard/summary");

        Assert.Null(summary.GetProperty("lastSourceCheckAt").GetString());
        Assert.Empty(summary.GetProperty("recentFailures").EnumerateArray());
    }

    [Fact]
    public async Task Migration_MatchesModelAndCreatesConstraints()
    {
        await Fixture.UseDbAsync(async db =>
        {
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
            Assert.False(db.Database.HasPendingModelChanges());
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => Fixture.SeedAsync(new WatchlistEntry()));
        await Assert.ThrowsAsync<DbUpdateException>(() => Fixture.SeedAsync(
            new Franchise { Name = "Ys" },
            new Franchise { Name = "YS" }));
    }

    [Fact]
    public async Task Health_ReturnsHealthyOverPlainHttp()
    {
        var health = await GetAsync("/api/health");

        Assert.Equal("healthy", health.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("localhost:5000", HttpStatusCode.OK)]
    [InlineData("127.0.0.1:5000", HttpStatusCode.OK)]
    [InlineData("[::1]:5000", HttpStatusCode.OK)]
    [InlineData("rebind.example", HttpStatusCode.BadRequest)]
    public async Task HostHeader_MustBeLocal(string host, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Host = host;

        Assert.Equal(expected, (await Client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task UnhandledExceptions_ReturnProblemWithoutDetails()
    {
        using var factory = Fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<INewsSourceService, BrokenSourceService>()));

        var problem = await AssertProblemAsync(
            await factory.CreateClient().GetAsync("/api/sources"),
            HttpStatusCode.InternalServerError);

        Assert.DoesNotContain("secret", problem.GetRawText());
    }

    [Fact]
    public async Task UnknownRoutesAndMediaTypes_ReturnProblems()
    {
        await AssertProblemAsync(await Client.GetAsync("/api/nothing"), HttpStatusCode.NotFound);
        await AssertProblemAsync(
            await Client.PostAsync("/api/sources", new StringContent("{}", Encoding.UTF8, "text/plain")),
            HttpStatusCode.UnsupportedMediaType);
    }

    private sealed class BrokenSourceService : INewsSourceService
    {
        public Task<IReadOnlyList<NewsSourceDto>> ListAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("secret");

        public Task<NewsSourceDto> CreateAsync(
            CreateNewsSourceRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<NewsSourceDto?> UpdateAsync(
            Guid id,
            UpdateNewsSourceRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
