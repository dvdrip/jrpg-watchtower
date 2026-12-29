using System.Data.Common;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public sealed class RssDiscoveryService(
    JrpgWatchtowerDbContext dbContext,
    INewsSourceProvider provider,
    ILogger<RssDiscoveryService> logger) : IRssDiscoveryService
{
    public async Task<int> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        var sources = await dbContext.NewsSources
            .AsNoTracking()
            .Where(source => source.IsActive &&
                             source.SourceType == NewsSourceType.Rss &&
                             source.FeedUrl != null)
            .ToListAsync(cancellationToken);

        var ingested = 0;
        foreach (var source in sources)
        {
            IReadOnlyCollection<DiscoveredNewsDto> items;
            try
            {
                items = await provider.RetrieveAsync(source.Id, source.FeedUrl!, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    exception,
                    "Unable to retrieve RSS source {SourceId} ({SourceName})",
                    source.Id,
                    source.Name);
                continue;
            }

            foreach (var item in items)
            {
                try
                {
                    if (await IngestAsync(source, item, cancellationToken))
                    {
                        ingested++;
                    }
                }
                catch (Exception exception) when (
                    !cancellationToken.IsCancellationRequested &&
                    (exception is DbUpdateException || exception.GetBaseException() is not DbException))
                {
                    logger.LogWarning(
                        exception,
                        "Unable to save RSS item {SourceUrl} from source {SourceId}",
                        item?.SourceUrl,
                        source.Id);
                }
                finally
                {
                    // A failed entity left in the tracker would fail every later save.
                    dbContext.ChangeTracker.Clear();
                }
            }

            var checkedAt = DateTimeOffset.UtcNow;
            await dbContext.NewsSources
                .Where(newsSource => newsSource.Id == source.Id)
                .ExecuteUpdateAsync(
                    update => update.SetProperty(newsSource => newsSource.LastCheckedAt, checkedAt),
                    cancellationToken);
        }

        return ingested;
    }

    private async Task<bool> IngestAsync(
        NewsSource source,
        DiscoveredNewsDto item,
        CancellationToken cancellationToken)
    {
        string normalizedUrl;
        try
        {
            normalizedUrl = NewsMetadataNormalizer.NormalizeUrl(item.SourceUrl);
        }
        catch (ArgumentException)
        {
            logger.LogWarning(
                "Skipping RSS item with invalid URL {SourceUrl} from source {SourceId}",
                item.SourceUrl,
                source.Id);
            return false;
        }

        var contentHash = NewsMetadataNormalizer.ComputeContentHash(
            item.Title,
            item.Description,
            normalizedUrl);

        var existingId = await dbContext.NewsItems
            .Where(newsItem =>
                newsItem.NormalizedUrl == normalizedUrl ||
                newsItem.ContentHash == contentHash)
            .OrderBy(newsItem => newsItem.NormalizedUrl == normalizedUrl ? 0 : 1)
            .ThenBy(newsItem => newsItem.DiscoveredAt)
            .Select(newsItem => (Guid?)newsItem.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var itemSource = new NewsItemSource
        {
            NewsSourceId = source.Id,
            SourceUrl = normalizedUrl,
            SourceTitle = Truncate(item.Title, 500),
            PublishedAt = item.PublishedAt,
            IsPrimarySource = source.ReliabilityLevel == ReliabilityLevel.Official,
            IsIndependentConfirmation = false
        };

        if (existingId is { } newsItemId)
        {
            var isLinked = await dbContext.NewsItemSources.AnyAsync(
                link => link.NewsItemId == newsItemId && link.NewsSourceId == source.Id,
                cancellationToken);
            if (!isLinked)
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

                // Locks the story, so that it can't be rejected without seeing the new source.
                await dbContext.NewsItems
                    .Where(newsItem => newsItem.Id == newsItemId)
                    .ExecuteUpdateAsync(
                        update => update.SetProperty(newsItem => newsItem.Title, newsItem => newsItem.Title),
                        cancellationToken);
                itemSource.NewsItemId = newsItemId;
                dbContext.NewsItemSources.Add(itemSource);
                await dbContext.SaveChangesAsync(cancellationToken);
                if (itemSource.IsPrimarySource)
                {
                    await dbContext.RequeueRejectedStoryAsync(newsItemId, cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            }

            return false;
        }

        dbContext.NewsItems.Add(new NewsItem
        {
            Title = Truncate(item.Title, 500),
            Description = item.Description is null ? null : Truncate(item.Description, 4000),
            OriginalUrl = item.SourceUrl,
            NormalizedUrl = normalizedUrl,
            PublishedAt = item.PublishedAt,
            ContentHash = contentHash,
            Sources = { itemSource }
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static string Truncate(string value, int maxLength) =>
        value[..Math.Min(value.Length, maxLength)];
}
