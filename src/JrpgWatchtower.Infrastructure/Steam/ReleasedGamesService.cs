using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JrpgWatchtower.Infrastructure.Steam;

public sealed class ReleasedGamesService(
    JrpgWatchtowerDbContext dbContext,
    SteamStoreClient steam,
    IOptions<SteamOptions> options,
    TimeProvider timeProvider,
    ILogger<ReleasedGamesService> logger) : IReleasedGamesService
{
    private const int MaxOlder = 60;
    private const int MaxRecent = 30;

    // A pick has to come this close to the best match.
    private const double MinimumShareOfBest = 0.65;

    private static readonly string[] SearchTags =
        ["JRPG", "CRPG", "Party-Based RPG", "Tactical RPG", "Turn-Based Combat", "Action RPG"];
    private static readonly string[] UnwantedTags = ["Hentai", "NSFW", "Massively Multiplayer", "MMORPG", "Idler"];
    private static readonly string[] UnwantedMainTags = ["Sexual Content", "Nudity", "Dating Sim"];

    public async Task<IReadOnlyList<ReleasedGameDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var recent = SteamGame.RecentSince(timeProvider.GetUtcNow());
        return await dbContext.UpcomingGames
            .AsNoTracking()
            .Where(game => game.IsReleased && game.ReleaseDate != null)
            .OrderByDescending(game => game.Match == null)
            .ThenByDescending(game => game.Match)
            .ThenByDescending(game => game.ReleaseDate)
            .ThenBy(game => game.Id)
            .Select(game => new ReleasedGameDto(
                game.Id,
                game.SteamAppId,
                game.Title,
                game.Summary,
                game.ImageUrl,
                game.ReleaseDate!.Value,
                game.ReleaseDate >= recent,
                game.Match == null,
                game.ReviewPercent,
                game.ReviewCount,
                game.IsEarlyAccess,
                game.Combat,
                game.HasParty,
                game.PartyQuote,
                game.PartySize,
                game.HasRecruiting,
                game.RecruitCount,
                game.IsRecruitCountSpoiler,
                game.HasTownBuilding,
                game.TownBuildingQuote,
                game.Players,
                game.IsHidden))
            .ToListAsync(cancellationToken);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Value.WishlistId))
        {
            return;
        }

        var steamId = options.Value.WishlistId.Trim();
        var wishlist = await steam.GetWishlistAsync(steamId, cancellationToken);
        var reviews = await steam.GetReviewsAsync(steamId, cancellationToken);
        if (reviews is null)
        {
            // Without the reviews, games the user already played would be suggested.
            logger.LogWarning("The Steam profile is private. Released games were not updated.");
            return;
        }

        IReadOnlyList<int>? owned = [];
        if (!string.IsNullOrWhiteSpace(options.Value.ApiKey))
        {
            owned = await steam.GetOwnedGamesAsync(steamId, options.Value.ApiKey.Trim(), cancellationToken);
            if (owned is null)
            {
                logger.LogWarning("Steam refused Steam:ApiKey or hides the list of owned games. Released games were not updated.");
                return;
            }
        }

        var tagNames = await steam.GetTagNamesAsync(cancellationToken);
        var likedIds = wishlist.Concat(reviews.Where(review => review.Value).Select(review => review.Key)).Distinct().ToList();
        var liked = (await steam.GetItemsAsync(likedIds, cancellationToken))
            .Where(item => SteamGame.IsRpg(SteamGame.ReadTags(item, tagNames)))
            .ToList();
        if (liked.Count == 0)
        {
            logger.LogWarning("Found no RPGs on the Steam wishlist or in the reviews. Released games were not updated.");
            return;
        }

        var (candidates, isComplete) = await FindCandidatesAsync(tagNames, cancellationToken);
        var saved = await dbContext.UpcomingGames.ToDictionaryAsync(game => game.SteamAppId, cancellationToken);
        var known = wishlist.Concat(reviews.Keys).Concat(owned).ToHashSet();
        var picks = Pick(candidates, liked, tagNames, id =>
            known.Contains(id) || saved.GetValueOrDefault(id) is { } game && (game.IsHidden || game.Match is null));
        if (picks.Count == 0)
        {
            logger.LogWarning("Steam returned no matching released games. The list was not updated.");
            return;
        }

        var details = (await steam.GetItemsAsync([.. picks.Keys], cancellationToken)).DistinctBy(item => item.Appid).ToList();
        var now = timeProvider.GetUtcNow();
        foreach (var item in details.Where(item => item.Release is not null))
        {
            var game = saved.GetValueOrDefault(item.Appid);
            if (game is null)
            {
                game = new UpcomingGame { SteamAppId = item.Appid, CreatedAt = now };
                dbContext.UpcomingGames.Add(game);
            }

            SteamGame.Update(game, item, SteamGame.ReadTags(item, tagNames), now);
            game.Match = picks[item.Appid];
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // A search that found nothing says little about the games it found last time.
        var removed = saved.Values
            .Where(game => game.Match is not null &&
                (known.Contains(game.SteamAppId) || isComplete && !picks.ContainsKey(game.SteamAppId)))
            .Select(game => game.Id)
            .ToList();
        await dbContext.UpcomingGames.DeleteVisibleAsync(removed, cancellationToken);
    }

    private async Task<(List<SteamStoreItem> Items, bool IsComplete)> FindCandidatesAsync(
        IReadOnlyDictionary<int, string> tagNames,
        CancellationToken cancellationToken)
    {
        var found = new Dictionary<int, SteamStoreItem>();
        var isComplete = true;
        foreach (var tag in tagNames.Where(tag => SearchTags.Contains(tag.Value, StringComparer.OrdinalIgnoreCase)))
        {
            var items = await steam.SearchReleasedAsync(tag.Key, cancellationToken);
            if (items.Count == 0)
            {
                logger.LogWarning("Steam found no released games for {Tag}.", tag.Value);
                isComplete = false;
            }

            foreach (var item in items)
            {
                found.TryAdd(item.Appid, item);
            }
        }

        return ([.. found.Values], isComplete);
    }

    private Dictionary<int, double> Pick(
        List<SteamStoreItem> candidates,
        List<SteamStoreItem> liked,
        IReadOnlyDictionary<int, string> tagNames,
        Func<int, bool> isTaken)
    {
        var taste = new GameTaste(liked, candidates);
        var recent = SteamGame.RecentSince(timeProvider.GetUtcNow());
        var scored = candidates
            .Where(item => !isTaken(item.Appid) && IsWanted(item, tagNames))
            .Select(item => (
                item.Appid,
                Score: taste.Score(item),
                IsRecent: SteamGame.ReadReleaseDay(item.Release) >= recent,
                Reviews: item.Reviews?.SummaryFiltered))
            .Where(item => item.Reviews is { } reviews &&
                (item.IsRecent
                    ? reviews is { PercentPositive: >= 80, ReviewCount: >= 100 }
                    : reviews is { PercentPositive: >= 85, ReviewCount: >= 500 }))
            .OrderByDescending(item => item.Score)
            .ToList();
        var minimum = scored.Count == 0 ? 0 : scored[0].Score * MinimumShareOfBest;

        return scored.Where(item => item.IsRecent && item.Score >= minimum).Take(MaxRecent)
            .Concat(scored.Where(item => !item.IsRecent && item.Score >= minimum).Take(MaxOlder))
            .ToDictionary(item => item.Appid, item => item.Score);
    }

    private static bool IsWanted(SteamStoreItem item, IReadOnlyDictionary<int, string> tagNames)
    {
        var tags = SteamGame.ReadTags(item, tagNames);
        return SteamGame.IsRpg(tags) &&
            !SteamGame.IsExtra(item) &&
            SteamGame.ReadReleaseDay(item.Release) is not null &&
            item.Categories?.PlayerIds?.Contains(SteamGame.SinglePlayerCategory) == true &&
            !UnwantedTags.Any(tags.Contains) &&
            !(item.Tags ?? []).Take(5).Any(tag =>
                UnwantedMainTags.Contains(tagNames.GetValueOrDefault(tag.TagId), StringComparer.OrdinalIgnoreCase));
    }
}
