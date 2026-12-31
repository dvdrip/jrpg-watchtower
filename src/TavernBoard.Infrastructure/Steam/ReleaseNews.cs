using System.Globalization;
using TavernBoard.Core.Entities;
using TavernBoard.Core.Enums;
using TavernBoard.Infrastructure.NewsSources;

namespace TavernBoard.Infrastructure.Steam;

// Turns a release or a new release date on Steam into a news story.
internal static class ReleaseNews
{
    public static NewsItem DateChanged(UpcomingGame game, DateTimeOffset changedAt)
    {
        var oldDate = Format(game.PreviousReleaseDate, game.PreviousReleasePrecision);
        var newDate = Format(game.ReleaseDate, game.ReleasePrecision);
        var title = newDate is null ? $"{game.Title} no longer has a release date"
            : oldDate is null || IsWithinPreviousPeriod(game) ? $"{game.Title} is coming {Preposition(game.ReleasePrecision)} {newDate}"
            : $"{game.Title} moved from {oldDate} to {newDate}";
        return Create(
            game,
            title,
            $"The release date on Steam changed. Before, it was {oldDate ?? "not known"}.",
            changedAt.UtcTicks.ToString(CultureInfo.InvariantCulture),
            changedAt);
    }

    public static NewsItem Released(UpcomingGame game, DateTimeOffset now) => Create(
        game,
        game.IsEarlyAccess ? $"{game.Title} is out in Early Access" : $"{game.Title} is out now",
        "The game came out on Steam.",
        "released",
        now);

    private static NewsItem Create(UpcomingGame game, string title, string description, string key, DateTimeOffset at)
    {
        var url = $"https://store.steampowered.com/app/{game.SteamAppId}";
        // Every change of a game has its own key, so it is saved once.
        var uniqueUrl = $"{url}#{key}";
        return new NewsItem
        {
            Title = title,
            Description = description,
            OriginalUrl = url,
            NormalizedUrl = uniqueUrl,
            ContentHash = NewsMetadataNormalizer.ComputeContentHash(title, null, uniqueUrl),
            PublishedAt = at,
            DiscoveredAt = at,
            SteamAppId = game.SteamAppId
        };
    }

    // A game planned for 2027 that gets a day in 2027 didn't move.
    private static bool IsWithinPreviousPeriod(UpcomingGame game) =>
        game.ReleasePrecision > game.PreviousReleasePrecision &&
        game.ReleaseDate is { } date &&
        Format(date, game.PreviousReleasePrecision) == Format(game.PreviousReleaseDate, game.PreviousReleasePrecision);

    private static string Preposition(ReleasePrecision precision) => precision == ReleasePrecision.Day ? "on" : "in";

    private static string? Format(DateOnly? date, ReleasePrecision precision) => (date, precision) switch
    {
        ({ } day, ReleasePrecision.Day) => day.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture),
        ({ } day, ReleasePrecision.Month) => day.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
        ({ } day, ReleasePrecision.Quarter) => string.Create(CultureInfo.InvariantCulture, $"Q{(day.Month + 2) / 3} {day.Year}"),
        ({ } day, ReleasePrecision.Year) => day.Year.ToString(CultureInfo.InvariantCulture),
        _ => null
    };
}
