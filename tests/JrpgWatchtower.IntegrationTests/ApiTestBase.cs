using System.Net;
using System.Text.Json;
using JrpgWatchtower.Core.Entities;

namespace JrpgWatchtower.IntegrationTests;

public abstract class ApiTestBase(ApiFixture fixture) : IClassFixture<ApiFixture>, IAsyncLifetime
{
    protected static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    protected ApiFixture Fixture { get; } = fixture;
    protected HttpClient Client { get; } = fixture.CreateClient();

    public Task InitializeAsync() => Fixture.ClearAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task<JsonElement> GetAsync(string url) =>
        await ReadAsync(await Client.GetAsync(url), HttpStatusCode.OK);

    protected static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected} but got {response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    protected static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var problem = await ReadAsync(response, expected);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((int)expected, problem.GetProperty("status").GetInt32());
        return problem;
    }

    protected static async Task AssertInvalidAsync(HttpResponseMessage response, string? member = null)
    {
        var errors = (await AssertProblemAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        Assert.NotEmpty(errors.EnumerateObject());
        if (member is not null)
        {
            Assert.Contains(member, errors.EnumerateObject().Select(error => error.Name));
        }
    }

    protected static string[] Strings(JsonElement array, string? property = null) =>
        array.EnumerateArray()
            .Select(item => (property is null ? item : item.GetProperty(property)).GetString()!)
            .ToArray();

    protected static string[] PropertyNames(JsonElement element) =>
        Sorted(element.EnumerateObject().Select(property => property.Name).ToArray());

    protected static string[] Sorted(params string[] names) => names.Order(StringComparer.Ordinal).ToArray();

    protected static NewsItem News(string title, DateTimeOffset? discoveredAt = null) => new()
    {
        Title = title,
        OriginalUrl = "https://news.example/story",
        NormalizedUrl = $"https://news.example/{Guid.NewGuid():N}",
        ContentHash = Guid.NewGuid().ToString("N"),
        DiscoveredAt = discoveredAt ?? Now
    };

    protected static NewsSource Source(string name) => new()
    {
        Name = name,
        WebsiteUrl = "https://source.example",
        CreatedAt = Now
    };
}
