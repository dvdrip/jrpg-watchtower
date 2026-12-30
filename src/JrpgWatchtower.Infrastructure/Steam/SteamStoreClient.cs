using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace JrpgWatchtower.Infrastructure.Steam;

public sealed class SteamOptions
{
    public const string SectionName = "Steam";

    // The 17-digit Steam ID whose public wishlist is followed.
    public string? WishlistId { get; set; }

    // Optional. Lets the worker read which games the account owns.
    public string? ApiKey { get; set; }
}

public sealed partial class SteamStoreClient(HttpClient httpClient)
{
    private const int BatchSize = 50;
    private const int SearchPages = 3;
    private const int SearchPageSize = 100;
    private const int MaxReviewPages = 20;

    // Most relevant first.
    private const int SearchSort = 12;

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
                    include_reviews = true,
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

    // Steam has no API for someone's reviews, so this reads the public profile page. The value says whether they liked the game.
    // A private profile gives null.
    public async Task<IReadOnlyDictionary<int, bool>?> GetReviewsAsync(string steamId, CancellationToken cancellationToken)
    {
        var reviews = new Dictionary<int, bool>();
        for (var page = 1; page <= MaxReviewPages; page++)
        {
            var html = await httpClient.GetStringAsync(
                $"https://steamcommunity.com/profiles/{Uri.EscapeDataString(steamId)}/recommended/?p={page}",
                cancellationToken);
            if (html.Contains("profile_private_info", StringComparison.Ordinal))
            {
                return null;
            }

            var before = reviews.Count;
            foreach (var box in html.Split("class=\"review_box\"").Skip(1))
            {
                if (AppLink().Match(box) is { Success: true } link && int.TryParse(link.Groups[1].ValueSpan, out var id))
                {
                    reviews.TryAdd(id, box.Contains("icon_thumbsUp", StringComparison.Ordinal));
                }
            }

            if (reviews.Count == before)
            {
                break;
            }
        }

        return reviews;
    }

    // Null when Steam refuses the key or doesn't share the library. An empty library gives an empty list.
    public async Task<IReadOnlyList<int>?> GetOwnedGamesAsync(string steamId, string apiKey, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/" +
            $"?steamid={Uri.EscapeDataString(steamId)}&include_played_free_games=true");
        // In a header, the key stays out of logged addresses.
        request.Headers.Add("x-webapi-key", apiKey);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<Envelope<OwnedGamesResponse>>(Json, cancellationToken);
        return body?.Response is { GameCount: not null } owned ? [.. (owned.Games ?? []).Select(game => game.Appid)] : null;
    }

    public async Task<IReadOnlyList<SteamStoreItem>> SearchReleasedAsync(int tagId, CancellationToken cancellationToken)
    {
        var items = new List<SteamStoreItem>();
        for (var page = 0; page < SearchPages; page++)
        {
            var input = JsonSerializer.Serialize(new
            {
                query = new
                {
                    start = page * SearchPageSize,
                    count = SearchPageSize,
                    sort = SearchSort,
                    filters = new
                    {
                        released_only = true,
                        type_filters = new { include_games = true },
                        tagids_must_match = new[] { new { tagids = new[] { tagId.ToString(CultureInfo.InvariantCulture) } } }
                    }
                },
                context = new { language = "english", country_code = "US" },
                data_request = new { include_release = true, include_reviews = true, include_tag_count = 20 }
            });
            var body = await GetAsync<Envelope<ItemsResponse>>(
                $"https://api.steampowered.com/IStoreQueryService/Query/v1/?input_json={Uri.EscapeDataString(input)}",
                cancellationToken);
            var found = body.Response?.StoreItems ?? [];
            items.AddRange(found.Where(item => item.Success == 1 && item.Name is not null));
            if (found.Count < SearchPageSize)
            {
                break;
            }
        }

        return items;
    }

    [GeneratedRegex(@"/app/(\d+)")]
    private static partial Regex AppLink();

    private async Task<T> GetAsync<T>(string url, CancellationToken cancellationToken) =>
        await httpClient.GetFromJsonAsync<T>(url, Json, cancellationToken)
            ?? throw new JsonException("Steam sent an empty answer.");

    private sealed record Envelope<T>(T? Response);

    private sealed record WishlistResponse(List<WishlistItem>? Items);

    private sealed record WishlistItem(int Appid);

    private sealed record OwnedGamesResponse(int? GameCount, List<OwnedGame>? Games);

    private sealed record OwnedGame(int Appid);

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
    SteamReviews? Reviews,
    string? FullDescriptionBbcode);

public sealed record SteamReviews(SteamReviewSummary? SummaryFiltered);

public sealed record SteamReviewSummary(int ReviewCount, int PercentPositive);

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
