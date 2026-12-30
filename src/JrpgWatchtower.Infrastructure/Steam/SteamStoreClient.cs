using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JrpgWatchtower.Infrastructure.Steam;

public sealed class SteamOptions
{
    public const string SectionName = "Steam";

    // The 17-digit Steam ID whose public wishlist is followed.
    public string? WishlistId { get; set; }
}

public sealed class SteamStoreClient(HttpClient httpClient)
{
    private const int BatchSize = 50;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<IReadOnlyList<int>> GetWishlistAsync(string steamId, CancellationToken cancellationToken)
    {
        var body = await GetAsync<Envelope<WishlistResponse>>(
            $"https://api.steampowered.com/IWishlistService/GetWishlist/v1/?steamid={Uri.EscapeDataString(steamId)}",
            cancellationToken);
        return body.Response?.Items?.Select(item => item.Appid).Distinct().ToList() ?? [];
    }

    public async Task<IReadOnlyDictionary<int, string>> GetTagNamesAsync(CancellationToken cancellationToken)
    {
        var tags = await GetAsync<List<TagName>>(
            "https://store.steampowered.com/tagdata/populartags/english",
            cancellationToken);
        return tags.DistinctBy(tag => tag.TagId).ToDictionary(tag => tag.TagId, tag => tag.Name);
    }

    public async Task<IReadOnlyList<SteamStoreItem>> GetItemsAsync(
        IReadOnlyList<int> appIds,
        CancellationToken cancellationToken)
    {
        var items = new List<SteamStoreItem>();
        foreach (var batch in appIds.Chunk(BatchSize))
        {
            var input = JsonSerializer.Serialize(new
            {
                ids = batch.Select(id => new { appid = id }),
                context = new { language = "english", country_code = "US" },
                data_request = new
                {
                    include_release = true,
                    include_basic_info = true,
                    include_assets = true,
                    include_tag_count = 20,
                    include_full_description = true
                }
            });
            var body = await GetAsync<Envelope<ItemsResponse>>(
                $"https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json={Uri.EscapeDataString(input)}",
                cancellationToken);
            items.AddRange(body.Response?.StoreItems?.Where(item => item.Success == 1 && item.Name is not null) ?? []);
        }

        return items;
    }

    private async Task<T> GetAsync<T>(string url, CancellationToken cancellationToken) =>
        await httpClient.GetFromJsonAsync<T>(url, Json, cancellationToken)
            ?? throw new JsonException("Steam sent an empty answer.");

    private sealed record Envelope<T>(T? Response);

    private sealed record WishlistResponse(List<WishlistItem>? Items);

    private sealed record WishlistItem(int Appid);

    private sealed record ItemsResponse(List<SteamStoreItem>? StoreItems);

    private sealed record TagName([property: JsonPropertyName("tagid")] int TagId, string Name);
}

public sealed record SteamStoreItem(
    int Appid,
    int Success,
    int Type,
    string? Name,
    SteamBasicInfo? BasicInfo,
    SteamRelease? Release,
    List<SteamTag>? Tags,
    SteamCategories? Categories,
    SteamAssets? Assets,
    string? FullDescriptionBbcode);

public sealed record SteamAssets(string? AssetUrlFormat, string? Header);

public sealed record SteamBasicInfo(string? ShortDescription);

public sealed record SteamRelease(
    long? SteamReleaseDate,
    bool IsComingSoon,
    bool IsEarlyAccess,
    string? ComingSoonDisplay);

public sealed record SteamTag([property: JsonPropertyName("tagid")] int TagId);

public sealed record SteamCategories(
    [property: JsonPropertyName("supported_player_categoryids")] List<int>? PlayerIds);
