using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace JrpgWatchtower.IntegrationTests;

public class SourcesApiTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    private const string Url = "/api/sources";

    [Fact]
    public async Task List_OrdersByName()
    {
        await Fixture.SeedAsync(Source("Gematsu"), Source("Atlus"), Source("Square Enix"));

        Assert.Equal(["Atlus", "Gematsu", "Square Enix"], Strings(await GetAsync(Url), "name"));
    }

    [Fact]
    public async Task Create_ReturnsCreatedSource()
    {
        var source = await ReadAsync(
            await Client.PostAsJsonAsync(Url, new
            {
                name = " Gematsu ",
                websiteUrl = " https://gematsu.example ",
                feedUrl = "https://gematsu.example/feed",
                sourceType = "Rss",
                reliabilityLevel = "High"
            }),
            HttpStatusCode.Created);

        Assert.Equal(
            Sorted("id", "name", "websiteUrl", "feedUrl", "sourceType", "isActive", "reliabilityLevel", "lastCheckedAt", "createdAt"),
            PropertyNames(source));
        Assert.Equal("Gematsu", source.GetProperty("name").GetString());
        Assert.Equal("https://gematsu.example", source.GetProperty("websiteUrl").GetString());
        Assert.Equal("Rss", source.GetProperty("sourceType").GetString());
        Assert.Equal("High", source.GetProperty("reliabilityLevel").GetString());
        Assert.True(source.GetProperty("isActive").GetBoolean());
        Assert.Equal(source.GetRawText(), (await GetAsync(Url))[0].GetRawText());
    }

    [Fact]
    public async Task Create_AllowsWebsiteWithoutFeed()
    {
        var source = await ReadAsync(
            await Client.PostAsJsonAsync(Url, new
            {
                name = "Atlus",
                websiteUrl = "http://atlus.example",
                feedUrl = "",
                sourceType = "Website",
                reliabilityLevel = "Official"
            }),
            HttpStatusCode.Created);

        Assert.Null(source.GetProperty("feedUrl").GetString());
    }

    [Theory]
    [InlineData("""{"websiteUrl":"https://a.example","sourceType":"Website","reliabilityLevel":"Low"}""", "name")]
    [InlineData("""{"name":"A","sourceType":"Website","reliabilityLevel":"Low"}""", "websiteUrl")]
    [InlineData("""{"name":"A","websiteUrl":"/relative","sourceType":"Website","reliabilityLevel":"Low"}""", "websiteUrl")]
    [InlineData("""{"name":"A","websiteUrl":"javascript:alert(1)","sourceType":"Website","reliabilityLevel":"Low"}""", "websiteUrl")]
    [InlineData("""{"name":"A","websiteUrl":"https://a.example","sourceType":"Rss","reliabilityLevel":"Low"}""", "feedUrl")]
    [InlineData("""{"name":"A","websiteUrl":"https://a.example","feedUrl":"ftp://a.example","sourceType":"Website","reliabilityLevel":"Low"}""", "feedUrl")]
    [InlineData("""{"name":"A","websiteUrl":"https://a.example","reliabilityLevel":"Low"}""", "sourceType")]
    [InlineData("""{"name":"A","websiteUrl":"https://a.example","sourceType":"Website"}""", "reliabilityLevel")]
    [InlineData("""{"name":"A","websiteUrl":"https://a.example","sourceType":1,"reliabilityLevel":"Low"}""", null)]
    [InlineData("""{"name":"A","websiteUrl":"https://a.example","sourceType":"Website","reliabilityLevel":"Great"}""", null)]
    public async Task Create_RejectsInvalidBodies(string json, string? member) =>
        await AssertInvalidAsync(
            await Client.PostAsync(Url, new StringContent(json, Encoding.UTF8, "application/json")),
            member);

    [Fact]
    public async Task Update_ChangesSourceAndCanDeactivateIt()
    {
        var existing = Source("Old");
        existing.LastCheckedAt = Now;
        await Fixture.SeedAsync(existing);

        var updated = await ReadAsync(
            await Client.PutAsJsonAsync($"{Url}/{existing.Id}", UpdateBody()),
            HttpStatusCode.OK);

        Assert.Equal("New", updated.GetProperty("name").GetString());
        Assert.False(updated.GetProperty("isActive").GetBoolean());
        Assert.Equal(Now, updated.GetProperty("lastCheckedAt").GetDateTimeOffset());
        Assert.Equal(updated.GetRawText(), (await GetAsync(Url))[0].GetRawText());
    }

    [Fact]
    public async Task Update_ReturnsNotFoundForUnknownSource() =>
        await AssertProblemAsync(
            await Client.PutAsJsonAsync($"{Url}/{Guid.NewGuid()}", UpdateBody()),
            HttpStatusCode.NotFound);

    [Fact]
    public async Task Update_RequiresIsActive() =>
        await AssertInvalidAsync(
            await Client.PutAsJsonAsync($"{Url}/{Guid.NewGuid()}", new
            {
                name = "A",
                websiteUrl = "https://a.example",
                sourceType = "Website",
                reliabilityLevel = "Low"
            }),
            "isActive");

    private static object UpdateBody() => new
    {
        name = "New",
        websiteUrl = "https://new.example",
        sourceType = "SearchProvider",
        reliabilityLevel = "Low",
        isActive = false
    };
}
