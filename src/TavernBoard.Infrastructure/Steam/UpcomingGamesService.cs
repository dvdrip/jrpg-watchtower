using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;
using TavernBoard.Core.Entities;
using TavernBoard.Infrastructure.Persistence;

namespace TavernBoard.Infrastructure.Steam;

public sealed class UpcomingGamesService(
    TavernBoardDbContext dbContext,
    SteamStoreClient steam,
    IOptions<SteamOptions> options,
    TimeProvider timeProvider,
    ILogger<UpcomingGamesService> logger) : IUpcomingGamesService
{
    private static readonly TimeSpan KeepUnconfirmed = TimeSpan.FromDays(7);

    public async Task<IReadOnlyList<UpcomingGameDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await dbContext.UpcomingGames
            .AsNoTracking()
            .Where(game => !game.IsReleased)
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
                game.PartySize,
                game.HasRecruiting,
                game.RecruitCount,
                game.IsRecruitCountSpoiler,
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

        var recent = SteamGame.RecentSince(now);
        var removed = new List<Guid>();
        var savedStories = (await dbContext.NewsItems
                .Where(story => story.SteamAppId != null)
                .Select(story => story.NormalizedUrl)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        foreach (var item in items.Where(item => item.Release is not null))
        {
            var tags = SteamGame.ReadTags(item, tagNames);
            var game = saved.GetValueOrDefault(item.Appid);
            if (!item.Release!.IsComingSoon && !(SteamGame.ReadReleaseDay(item.Release) >= recent))
            {
                if (game is { IsHidden: true })
                {
                    SteamGame.Update(game, item, tags, now);
                }
                else if (game is not null)
                {
                    removed.Add(game.Id);
                }

                continue;
            }

            if (game is null)
            {
                if (!SteamGame.IsRpg(tags) || SteamGame.IsExtra(item))
                {
                    continue;
                }

                game = new UpcomingGame { SteamAppId = item.Appid, CreatedAt = now };
                dbContext.UpcomingGames.Add(game);
            }

            var wasWaiting = game.Title.Length > 0 && !game.IsReleased;
            SteamGame.Update(game, item, tags, now);
            AddStory(game, wasWaiting, savedStories, now);
            // A wishlisted game no longer needs a reason to be listed.
            game.Match = null;
        }

        // Steam can stop answering for a game it took down, or only for a moment. Matches belong to ReleasedGamesService.
        removed.AddRange(saved.Values
            .Where(game => game.Match is null &&
                (!wishlist.Contains(game.SteamAppId) || now - game.UpdatedAt > KeepUnconfirmed))
            .Select(game => game.Id));
        await dbContext.SaveChangesAsync(cancellationToken);
        await dbContext.UpcomingGames.DeleteVisibleAsync(removed, cancellationToken);
    }

    // The story is saved together with the game, so a failed run can't lose or repeat it.
    private void AddStory(UpcomingGame game, bool wasWaiting, HashSet<string> savedStories, DateTimeOffset now)
    {
        var story = game switch
        {
            { IsHidden: true } => null,
            { IsReleased: true } => wasWaiting ? ReleaseNews.Released(game, now) : null,
            { ReleaseChangedAt: { } changedAt } => ReleaseNews.DateChanged(game, changedAt),
            _ => null
        };
        if (story is not null && savedStories.Add(story.NormalizedUrl))
        {
            dbContext.NewsItems.Add(story);
        }
    }
}
