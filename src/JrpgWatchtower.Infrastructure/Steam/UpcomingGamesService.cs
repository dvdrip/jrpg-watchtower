using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using JrpgWatchtower.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.Steam;

public sealed class UpcomingGamesService(
    JrpgWatchtowerDbContext dbContext,
    SteamStoreClient steam,
    IOptions<SteamOptions> options,
    TimeProvider timeProvider,
    ILogger<UpcomingGamesService> logger) : IUpcomingGamesService
{
    // Steam shows its dates in this time zone.
    private static readonly TimeZoneInfo SteamTime = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    private const string ImageBaseUrl = "https://shared.akamai.steamstatic.com/store_item_assets/";
    private const int MultiplayerCategory = 1;
    private const int DemoType = 1;
    private const int MusicType = 11;
    private static readonly string[] ExtraNames = ["Soundtrack", "Art Book", "Artbook"];
    private static readonly TimeSpan KeepUnconfirmed = TimeSpan.FromDays(7);

    private static readonly (int Id, string Name)[] PlayerCategories =
        [(2, "Single-player"), (38, "Online co-op"), (39, "Local co-op"), (36, "Online PvP"), (20, "MMO")];

    public async Task<IReadOnlyList<UpcomingGameDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await dbContext.UpcomingGames
            .AsNoTracking()
            .OrderBy(game => game.ReleaseDate == null)
            .ThenBy(game => game.ReleaseDate)
            .ThenByDescending(game => game.ReleasePrecision)
            .ThenBy(game => game.Title)
            .ThenBy(game => game.Id)
            .Select(game => new UpcomingGameDto(
                game.Id,
                game.SteamAppId,
                game.Title,
                game.Summary,
                game.ImageUrl,
                game.ReleaseDate,
                game.ReleasePrecision,
                game.PreviousReleaseDate,
                game.PreviousReleasePrecision,
                game.ReleaseChangedAt,
                game.IsEarlyAccess,
                game.Combat,
                game.HasParty,
                game.PartyQuote,
                game.HasTownBuilding,
                game.TownBuildingQuote,
                game.Players,
                game.IsHidden))
            .ToListAsync(cancellationToken);

    public async Task<bool> SetHiddenAsync(Guid id, bool isHidden, CancellationToken cancellationToken = default) =>
        await dbContext.UpcomingGames
            .Where(game => game.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(game => game.IsHidden, isHidden), cancellationToken) > 0;

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Value.WishlistId))
        {
            return;
        }

        var wishlist = await steam.GetWishlistAsync(options.Value.WishlistId.Trim(), cancellationToken);
        if (wishlist.Count == 0)
        {
            // A private wishlist looks the same as an empty one, so nothing is removed.
            logger.LogWarning("The Steam wishlist is empty or private. Upcoming games were not updated.");
            return;
        }

        var tagNames = await steam.GetTagNamesAsync(cancellationToken);
        var items = (await steam.GetItemsAsync(wishlist, cancellationToken)).DistinctBy(item => item.Appid).ToList();
        var saved = await dbContext.UpcomingGames.ToDictionaryAsync(game => game.SteamAppId, cancellationToken);
        var now = timeProvider.GetUtcNow();

        foreach (var item in items)
        {
            var tags = (item.Tags ?? [])
                .Select(tag => tagNames.GetValueOrDefault(tag.TagId))
                .OfType<string>()
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var game = saved.GetValueOrDefault(item.Appid);
            if (item.Release is not { IsComingSoon: true })
            {
                if (game is not null)
                {
                    dbContext.UpcomingGames.Remove(game);
                }

                continue;
            }

            if (game is null)
            {
                if (!IsRpg(tags) || IsExtra(item))
                {
                    continue;
                }

                game = new UpcomingGame { SteamAppId = item.Appid, CreatedAt = now };
                Update(game, item, tags, now, isNew: true);
                dbContext.UpcomingGames.Add(game);
            }
            else
            {
                Update(game, item, tags, now, isNew: false);
            }
        }

        // Steam can stop answering for a game it took down, or only for a moment.
        dbContext.UpcomingGames.RemoveRange(saved.Values.Where(game =>
            !wishlist.Contains(game.SteamAppId) || now - game.UpdatedAt > KeepUnconfirmed));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static bool IsRpg(HashSet<string> tags) =>
        tags.Any(tag => tag.EndsWith("RPG", StringComparison.OrdinalIgnoreCase));

    // Expansions stay: they are DLC too.
    private static bool IsExtra(SteamStoreItem item) =>
        item.Type is DemoType or MusicType ||
        ExtraNames.Any(name => item.Name!.Contains(name, StringComparison.OrdinalIgnoreCase));

    private static string ReadPlayers(List<int> ids)
    {
        var names = PlayerCategories.Where(category => ids.Contains(category.Id)).Select(category => category.Name).ToList();
        if (ids.Contains(MultiplayerCategory) && !names.Exists(name => name != PlayerCategories[0].Name))
        {
            names.Add("Multiplayer");
        }

        return string.Join(", ", names);
    }

    private static string? ReadImageUrl(SteamAssets? assets)
    {
        if (string.IsNullOrEmpty(assets?.Header) || string.IsNullOrEmpty(assets.AssetUrlFormat))
        {
            return null;
        }

        var url = ImageBaseUrl + assets.AssetUrlFormat.Replace("${FILENAME}", assets.Header, StringComparison.Ordinal);
        return url.Length <= UpcomingGameConfiguration.UrlLength ? url : null;
    }

    private static void Update(
        UpcomingGame game,
        SteamStoreItem item,
        HashSet<string> tags,
        DateTimeOffset now,
        bool isNew)
    {
        var (date, precision) = ReadRelease(item.Release!);
        if (!isNew && (game.ReleaseDate != date || game.ReleasePrecision != precision))
        {
            game.PreviousReleaseDate = game.ReleaseDate;
            game.PreviousReleasePrecision = game.ReleasePrecision;
            game.ReleaseChangedAt = now;
        }

        var summary = item.BasicInfo?.ShortDescription?.Trim() ?? string.Empty;
        var facts = GameplayFacts.Read(tags, summary, item.FullDescriptionBbcode ?? string.Empty);
        game.Title = Shorten(item.Name!.Trim(), UpcomingGameConfiguration.TitleLength);
        game.Summary = Shorten(summary, UpcomingGameConfiguration.TextLength);
        game.ImageUrl = ReadImageUrl(item.Assets);
        game.ReleaseDate = date;
        game.ReleasePrecision = precision;
        game.IsEarlyAccess = item.Release!.IsEarlyAccess;
        game.Combat = facts.Combat;
        game.HasParty = facts.HasParty;
        game.PartyQuote = facts.PartyQuote;
        game.HasTownBuilding = facts.HasTownBuilding;
        game.TownBuildingQuote = facts.TownBuildingQuote;
        game.Players = ReadPlayers(item.Categories?.PlayerIds ?? []);
        game.UpdatedAt = now;
    }

    private static (DateOnly? Date, ReleasePrecision Precision) ReadRelease(SteamRelease release)
    {
        var precision = release.ComingSoonDisplay switch
        {
            "date_full" => ReleasePrecision.Day,
            "date_month" => ReleasePrecision.Month,
            "date_quarter" => ReleasePrecision.Quarter,
            "date_year" => ReleasePrecision.Year,
            _ => ReleasePrecision.Unknown
        };
        if (precision == ReleasePrecision.Unknown || release.SteamReleaseDate is not > 0)
        {
            return (null, ReleasePrecision.Unknown);
        }

        var released = TimeZoneInfo.ConvertTime(
            DateTimeOffset.FromUnixTimeSeconds(release.SteamReleaseDate.Value),
            SteamTime);
        return (DateOnly.FromDateTime(released.DateTime), precision);
    }

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length];
}
