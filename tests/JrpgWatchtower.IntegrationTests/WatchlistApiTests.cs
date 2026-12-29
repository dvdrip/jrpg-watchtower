using System.Net;
using System.Net.Http.Json;
using System.Text;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests;

public class WatchlistApiTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    private const string Url = "/api/watchlist";

    [Fact]
    public async Task List_OrdersByActiveThenPriorityThenName()
    {
        await Fixture.SeedAsync(
            Entry("Inactive high", WatchlistPriority.High, isActive: false),
            Entry("Low", WatchlistPriority.Low),
            Entry("B high", WatchlistPriority.High),
            Entry("Medium", WatchlistPriority.Medium),
            new WatchlistEntry { Franchise = new Franchise { Name = "A high" }, Priority = WatchlistPriority.High });

        var entries = await GetAsync(Url);

        Assert.Equal(["A high", "B high", "Medium", "Low", "Inactive high"], Strings(entries, "name"));
        Assert.Equal("Franchise", entries[0].GetProperty("targetType").GetString());
        Assert.Equal("Game", entries[1].GetProperty("targetType").GetString());
    }

    [Theory]
    [InlineData("Game")]
    [InlineData("Franchise")]
    public async Task Create_ReturnsTrimmedAndDeduplicatedEntry(string targetType)
    {
        var response = await Client.PostAsJsonAsync(Url, new
        {
            targetType,
            name = "  Trails  ",
            description = " Long series ",
            priority = "High",
            aliases = new[] { " Kiseki ", "KISEKI", "軌跡", "イース", "いーす" },
            excludedTopics = new[] { "Merch", "merch " }
        });

        var entry = await ReadAsync(response, HttpStatusCode.Created);
        Assert.Equal(
            Sorted("id", "targetType", "name", "description", "priority", "isActive", "createdAt", "aliases", "excludedTopics"),
            PropertyNames(entry));
        Assert.Equal(targetType, entry.GetProperty("targetType").GetString());
        Assert.Equal("Trails", entry.GetProperty("name").GetString());
        Assert.Equal("Long series", entry.GetProperty("description").GetString());
        Assert.Equal("High", entry.GetProperty("priority").GetString());
        Assert.True(entry.GetProperty("isActive").GetBoolean());
        Assert.Equal(["Kiseki", "イース", "軌跡"], Strings(entry.GetProperty("aliases")).Order(StringComparer.Ordinal));
        Assert.Equal(["Merch"], Strings(entry.GetProperty("excludedTopics")));
        Assert.Equal(entry.GetRawText(), (await GetAsync(Url))[0].GetRawText());
    }

    [Theory]
    [InlineData("Game")]
    [InlineData("Franchise")]
    public async Task Create_ReusesExistingTargetIgnoringCase(string targetType)
    {
        await Fixture.SeedAsync(
            new Game { Title = "Persona", Description = "Kept" },
            new Franchise { Name = "Persona", Description = "Kept" });

        var entry = await ReadAsync(
            await Client.PostAsJsonAsync(Url, Body(targetType, "PERSONA", "Ignored")),
            HttpStatusCode.Created);

        Assert.Equal("Persona", entry.GetProperty("name").GetString());
        Assert.Equal("Kept", entry.GetProperty("description").GetString());
        Assert.Equal(1, await Fixture.QueryDbAsync(db => db.Games.CountAsync()));
        Assert.Equal(1, await Fixture.QueryDbAsync(db => db.Franchises.CountAsync()));
    }

    [Theory]
    [InlineData("Game")]
    [InlineData("Franchise")]
    public async Task Create_ReturnsConflictWhenTargetIsAlreadyWatched(string targetType)
    {
        await ReadAsync(await Client.PostAsJsonAsync(Url, Body(targetType, "Ys")), HttpStatusCode.Created);

        await AssertProblemAsync(await Client.PostAsJsonAsync(Url, Body(targetType, "ys")), HttpStatusCode.Conflict);

        Assert.Single((await GetAsync(Url)).EnumerateArray());
    }

    [Theory]
    [InlineData("Game")]
    [InlineData("Franchise")]
    public async Task Create_ConcurrentRequestsForOneTargetCreateOneEntry(string targetType)
    {
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => Client.PostAsJsonAsync(Url, Body(targetType, "Suikoden"))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Single((await GetAsync(Url)).EnumerateArray());
    }

    [Fact]
    public async Task Create_ReturnsConflictWhenAnotherWriterWinsTheUniqueIndexRace()
    {
        using var factory = Fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<JrpgWatchtowerDbContext>(options =>
                options.AddInterceptors(new RivalFranchiseInterceptor(Fixture)))));

        var response = await factory.CreateClient().PostAsJsonAsync(Url, Body("Franchise", "Tales"));

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Empty((await GetAsync(Url)).EnumerateArray());
    }

    public static TheoryData<string, string?> InvalidBodies => new()
    {
        { """{"name":"X","priority":"Low","aliases":[],"excludedTopics":[]}""", "targetType" },
        { """{"targetType":"Game","priority":"Low","aliases":[],"excludedTopics":[]}""", "name" },
        { """{"targetType":"Game","name":"  ","priority":"Low","aliases":[],"excludedTopics":[]}""", "name" },
        { $$"""{"targetType":"Game","name":"{{new string('x', 201)}}","priority":"Low","aliases":[],"excludedTopics":[]}""", "name" },
        { $$"""{"targetType":"Game","name":"X","description":"{{new string('x', 4001)}}","priority":"Low","aliases":[],"excludedTopics":[]}""", "description" },
        { """{"targetType":"Game","name":"X","aliases":[],"excludedTopics":[]}""", "priority" },
        { """{"targetType":"Game","name":"X","priority":"Low","excludedTopics":[]}""", "aliases" },
        { """{"targetType":"Game","name":"X","priority":"Low","aliases":[]}""", "excludedTopics" },
        { """{"targetType":"Game","name":"X","priority":"Low","aliases":["ok"," "],"excludedTopics":[]}""", "aliases[1]" },
        { """{"targetType":"Game","name":"X","priority":"Low","aliases":[null],"excludedTopics":[]}""", "aliases[0]" },
        { $$"""{"targetType":"Game","name":"X","priority":"Low","aliases":[],"excludedTopics":["{{new string('x', 201)}}"]}""", "excludedTopics[0]" },
        { """{"targetType":0,"name":"X","priority":"Low","aliases":[],"excludedTopics":[]}""", null },
        { """{"targetType":"Game","name":"X","priority":2,"aliases":[],"excludedTopics":[]}""", null },
        { """{"targetType":"Game","name":"X","priority":"2","aliases":[],"excludedTopics":[]}""", null },
        { """{"targetType":"Game","name":"X","priority":"Medium, High","aliases":[],"excludedTopics":[]}""", "priority" },
        { """{"targetType":"Game","name":"X","priority":"Urgent","aliases":[],"excludedTopics":[]}""", null },
        { "{", null },
        { "", null }
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Create_RejectsInvalidBodies(string json, string? member)
    {
        var response = await Client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json"));

        await AssertInvalidAsync(response, member);
        Assert.Empty((await GetAsync(Url)).EnumerateArray());
    }

    [Fact]
    public async Task Update_ReplacesSettingsAndTerms()
    {
        var entry = Entry("Ys", WatchlistPriority.Low);
        entry.Aliases = [new() { Alias = "keep" }, new() { Alias = "remove" }, new() { Alias = "recase" }];
        entry.ExcludedTopics = [new() { Topic = "old" }];
        await Fixture.SeedAsync(entry);

        var updated = await ReadAsync(
            await Client.PutAsJsonAsync($"{Url}/{entry.Id}", new
            {
                priority = "High",
                isActive = false,
                aliases = new[] { "keep", "RECASE", "new", "NEW" },
                excludedTopics = Array.Empty<string>()
            }),
            HttpStatusCode.OK);

        Assert.Equal("High", updated.GetProperty("priority").GetString());
        Assert.False(updated.GetProperty("isActive").GetBoolean());
        Assert.Equal(["keep", "new", "RECASE"], Strings(updated.GetProperty("aliases")));
        Assert.Empty(updated.GetProperty("excludedTopics").EnumerateArray());
        Assert.Equal(updated.GetRawText(), (await GetAsync(Url))[0].GetRawText());
    }

    [Theory]
    [InlineData("Æon", "AEon")]
    [InlineData("ß", "ss")]
    [InlineData("イース", "いーす")]
    public async Task Create_DropsTermsTheDatabaseTreatsAsEqual(string first, string second)
    {
        var entry = await ReadAsync(
            await Client.PostAsJsonAsync(Url, new
            {
                targetType = "Game",
                name = "Ys",
                priority = "Low",
                aliases = new[] { first, second, "other" },
                excludedTopics = new[] { second, first }
            }),
            HttpStatusCode.Created);

        Assert.Equal(Sorted(first, "other"), Sorted(Strings(entry.GetProperty("aliases"))));
        Assert.Equal([second], Strings(entry.GetProperty("excludedTopics")));
    }

    [Theory]
    [InlineData("Æon", "AEon")]
    [InlineData("ß", "ss")]
    public async Task Update_AcceptsTermsEqualToExistingOnes(string existing, string added)
    {
        var entry = Entry("Ys", WatchlistPriority.Low);
        entry.Aliases = [new() { Alias = existing }];
        entry.ExcludedTopics = [new() { Topic = existing }];
        await Fixture.SeedAsync(entry);

        var updated = await ReadAsync(
            await Client.PutAsJsonAsync($"{Url}/{entry.Id}", new
            {
                priority = "Low",
                isActive = true,
                aliases = new[] { existing, added },
                excludedTopics = new[] { added }
            }),
            HttpStatusCode.OK);

        Assert.Equal([existing], Strings(updated.GetProperty("aliases")));
        Assert.Equal([added], Strings(updated.GetProperty("excludedTopics")));
    }

    [Theory]
    [InlineData("""{"isActive":true,"aliases":[],"excludedTopics":[]}""", "priority")]
    [InlineData("""{"priority":"Low","aliases":[],"excludedTopics":[]}""", "isActive")]
    [InlineData("""{"priority":"Low","isActive":true,"aliases":[""],"excludedTopics":[]}""", "aliases[0]")]
    public async Task Update_RejectsInvalidBodies(string json, string member) =>
        await AssertInvalidAsync(
            await Client.PutAsync($"{Url}/{Guid.NewGuid()}", new StringContent(json, Encoding.UTF8, "application/json")),
            member);

    [Fact]
    public async Task Update_ReturnsNotFoundForUnknownEntry() =>
        await AssertProblemAsync(
            await Client.PutAsJsonAsync($"{Url}/{Guid.NewGuid()}", new
            {
                priority = "Low",
                isActive = true,
                aliases = Array.Empty<string>(),
                excludedTopics = Array.Empty<string>()
            }),
            HttpStatusCode.NotFound);

    [Fact]
    public async Task Delete_RemovesEntryButKeepsTarget()
    {
        var entry = Entry("Ys", WatchlistPriority.Low);
        entry.Aliases = [new() { Alias = "alias" }];
        await Fixture.SeedAsync(entry);

        var response = await Client.DeleteAsync($"{Url}/{entry.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty((await GetAsync(Url)).EnumerateArray());
        Assert.Equal(1, await Fixture.QueryDbAsync(db => db.Games.CountAsync()));
        await AssertProblemAsync(await Client.DeleteAsync($"{Url}/{entry.Id}"), HttpStatusCode.NotFound);
    }

    private static WatchlistEntry Entry(string name, WatchlistPriority priority, bool isActive = true) => new()
    {
        Game = new Game { Title = name },
        Priority = priority,
        IsActive = isActive
    };

    private static object Body(string targetType, string name, string? description = null) => new
    {
        targetType,
        name,
        description,
        priority = "Medium",
        aliases = Array.Empty<string>(),
        excludedTopics = Array.Empty<string>()
    };

    private sealed class RivalFranchiseInterceptor(ApiFixture fixture) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await fixture.SeedAsync(new Franchise { Name = "Tales" });
            return result;
        }
    }
}
