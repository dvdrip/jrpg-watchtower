using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Xml;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public sealed class RssDiscoveryService(
    JrpgWatchtowerDbContext dbContext,
    INewsSourceProvider provider,
    ILogger<RssDiscoveryService> logger) : IRssDiscoveryService
{
    public async Task<int> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        var sources = await dbContext.NewsSources
            .Where(source => source.IsActive &&
                             source.SourceType == NewsSourceType.Rss &&
                             source.FeedUrl != null)
            .ToListAsync(cancellationToken);

        var ingested = 0;
        foreach (var source in sources)
        {
            try
            {
                var items = await provider.RetrieveAsync(source.Id, source.FeedUrl!, cancellationToken);
                foreach (var item in items)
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
                        continue;
                    }

                    var contentHash = NewsMetadataNormalizer.ComputeContentHash(
                        item.Title,
                        item.Description,
                        normalizedUrl);

                    var existing = await dbContext.NewsItems
                        .Where(newsItem =>
                            newsItem.NormalizedUrl == normalizedUrl ||
                            newsItem.ContentHash == contentHash)
                        .OrderBy(newsItem => newsItem.DiscoveredAt)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (existing is not null)
                    {
                        continue;
                    }

                    var newsItem = new NewsItem
                    {
                        Title = item.Title[..Math.Min(item.Title.Length, 500)],
                        Description = item.Description is null
                            ? null
                            : item.Description[..Math.Min(item.Description.Length, 4000)],
                        OriginalUrl = item.SourceUrl,
                        NormalizedUrl = normalizedUrl,
                        PublishedAt = item.PublishedAt,
                        ContentHash = contentHash
                    };

                    newsItem.Sources.Add(new NewsItemSource
                    {
                        NewsItem = newsItem,
                        NewsSourceId = source.Id,
                        SourceUrl = normalizedUrl,
                        SourceTitle = item.Title[..Math.Min(item.Title.Length, 500)],
                        PublishedAt = item.PublishedAt,
                        IsPrimarySource = source.ReliabilityLevel == ReliabilityLevel.Official,
                        IsIndependentConfirmation = false
                    });

                    dbContext.NewsItems.Add(newsItem);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    ingested++;
                }

                source.LastCheckedAt = DateTimeOffset.UtcNow;
            }
            catch (Exception exception) when (
                !cancellationToken.IsCancellationRequested &&
                exception is HttpRequestException or
                TaskCanceledException or
                XmlException or
                InvalidOperationException)
            {
                logger.LogWarning(
                    exception,
                    "Unable to retrieve RSS source {SourceId} ({SourceName})",
                    source.Id,
                    source.Name);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return ingested;
    }
}
