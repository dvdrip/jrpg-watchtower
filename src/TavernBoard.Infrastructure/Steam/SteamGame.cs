using Microsoft.EntityFrameworkCore;
using TavernBoard.Core.Entities;
using TavernBoard.Core.Enums;
using TavernBoard.Infrastructure.Persistence.Configurations;

namespace TavernBoard.Infrastructure.Steam;

// Turns Steam's store data into a saved game.
internal static class SteamGame
{
    public const int SinglePlayerCategory = 2;

    private const int RecentDays = 90;

    // The year 9000. Anything later is a mistake in the store.
    private const long MaxDate = 221_845_392_000;

    // Steam shows its dates in this time zone.
    private static readonly TimeZoneInfo SteamTime = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    private const string ImageBaseUrl = "https://shared.akamai.steamstatic.com/store_item_assets/";
    private const int MultiplayerCategory = 1;
    private const int DemoType = 1;
    private const int MusicType = 11;
    private static readonly string[] ExtraNames = ["Soundtrack", "Art Book", "Artbook"];

    private static readonly (int Id, string Name)[] PlayerCategories =
        [(SinglePlayerCategory, "Single-player"), (38, "Online co-op"), (39, "Local co-op"), (36, "Online PvP"), (20, "MMO")];

    public static DateOnly RecentSince(DateTimeOffset now) =>
        DateOnly.FromDateTime(now.UtcDateTime).AddDays(-RecentDays);

    // A hidden game stays saved whatever happens to it, or it could be suggested again.
    public static Task<int> DeleteVisibleAsync(
        this DbSet<UpcomingGame> games,
        List<Guid> ids,
        CancellationToken cancellationToken) =>
        games.Where(game => ids.Contains(game.Id) && !game.IsHidden).ExecuteDeleteAsync(cancellationToken);

    public static HashSet<string> ReadTags(SteamStoreItem item, IReadOnlyDictionary<int, string> tagNames) =>
        (item.Tags ?? [])
            .Select(tag => tagNames.GetValueOrDefault(tag.TagId))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static DateOnly? ReadReleaseDay(SteamRelease? release) =>
        release is { IsComingSoon: false, SteamReleaseDate: > 0 and < MaxDate } ? ReadDay(release.SteamReleaseDate.Value) : null;

    public static bool IsRpg(HashSet<string> tags) =>
        tags.Any(tag => tag.EndsWith("RPG", StringComparison.OrdinalIgnoreCase));

    // Expansions stay: they are DLC too.
    public static bool IsExtra(SteamStoreItem item) =>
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

    public static void Update(
        UpcomingGame game,
        SteamStoreItem item,
        HashSet<string> tags,
        DateTimeOffset now)
    {
        var (date, precision) = ReadRelease(item.Release!);
        var isNew = game.Title.Length == 0;
        if (!isNew && !game.IsReleased && item.Release!.IsComingSoon &&
            ReleaseNews.Format(game.ReleaseDate, game.ReleasePrecision) != ReleaseNews.Format(date, precision))
        {
            game.PreviousReleaseDate = game.ReleaseDate;
            game.PreviousReleasePrecision = game.ReleasePrecision;
            game.ReleaseChangedAt = now;
        }

        var summary = item.BasicInfo?.ShortDescription?.Trim() ?? string.Empty;
        var facts = GameplayFacts.Read(tags, summary, item.FullDescriptionBbcode ?? string.Empty);
        var known = CheckedGame.BySteamAppId.GetValueOrDefault(game.SteamAppId);
        game.Title = Shorten(item.Name!.Trim(), UpcomingGameConfiguration.TitleLength);
        game.Summary = Shorten(summary, UpcomingGameConfiguration.TextLength);
        game.ImageUrl = ReadImageUrl(item.Assets);
        game.ReleaseDate = date;
        game.ReleasePrecision = precision;
        game.IsReleased = !item.Release!.IsComingSoon;
        game.ReviewPercent = item.Reviews?.SummaryFiltered?.PercentPositive;
        game.ReviewCount = item.Reviews?.SummaryFiltered?.ReviewCount;
        game.IsEarlyAccess = item.Release!.IsEarlyAccess;
        game.Combat = facts.Combat;
        game.HasParty = known?.PartySize is { } size ? size != CheckedGame.Solo : facts.HasParty;
        game.PartyQuote = facts.PartyQuote;
        game.PartySize = known?.PartySize ?? facts.PartySize;
        game.HasRecruiting = known?.HasRecruiting ?? (facts.HasRecruiting ? true : null);
        game.RecruitCount = known?.HasRecruiting == false ? null : known?.RecruitCount ?? facts.RecruitCount;
        game.IsRecruitCountSpoiler = known?.IsRecruitCountSpoiler ?? false;
        game.HasTownBuilding = known?.HasTownBuilding ?? (facts.HasTownBuilding ? true : null);
        game.TownBuildingQuote = facts.TownBuildingQuote;
        game.Players = ReadPlayers(item.Categories?.PlayerIds ?? []);
        game.UpdatedAt = now;
    }

    private static (DateOnly? Date, ReleasePrecision Precision) ReadRelease(SteamRelease release)
    {
        if (!release.IsComingSoon)
        {
            return ReadReleaseDay(release) is { } day ? (day, ReleasePrecision.Day) : (null, ReleasePrecision.Unknown);
        }

        var precision = release.ComingSoonDisplay switch
        {
            "date_full" => ReleasePrecision.Day,
            "date_month" => ReleasePrecision.Month,
            "date_quarter" => ReleasePrecision.Quarter,
            "date_year" => ReleasePrecision.Year,
            _ => ReleasePrecision.Unknown
        };
        if (precision == ReleasePrecision.Unknown || release.SteamReleaseDate is not (> 0 and < MaxDate))
        {
            return (null, ReleasePrecision.Unknown);
        }

        return (ReadDay(release.SteamReleaseDate.Value), precision);
    }

    private static DateOnly ReadDay(long unixSeconds) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(unixSeconds), SteamTime).DateTime);

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length];
}
