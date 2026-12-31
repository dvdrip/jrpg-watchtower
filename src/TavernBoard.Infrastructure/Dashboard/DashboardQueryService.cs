using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using TavernBoard.Application.DTOs;
using TavernBoard.Application.Interfaces;
using TavernBoard.Core.Entities;
using TavernBoard.Infrastructure.Persistence;

namespace TavernBoard.Infrastructure.Dashboard;

public sealed class DashboardQueryService(TavernBoardDbContext dbContext) : IDashboardQueryService
{
    private const string SteamSourceName = "Steam release dates";

    private static readonly Expression<Func<NewsItem, NewsListItemDto>> NewsProjection = item => new NewsListItemDto(
        item.Id,
        item.Title,
        item.OriginalUrl,
        item.PublishedAt,
        item.DiscoveredAt,
        item.Sources.Select(source => source.NewsSource.Name).ToList(),
        item.SteamAppId);

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var since = DateTimeOffset.UtcNow.AddHours(-24);

        return new DashboardSummaryDto(
            await dbContext.WatchlistEntries.CountAsync(entry => entry.IsActive, cancellationToken),
            await dbContext.NewsSources.CountAsync(source => source.IsActive, cancellationToken),
            await dbContext.NewsItems.CountAsync(cancellationToken),
            await dbContext.NewsItems.CountAsync(item => item.DiscoveredAt >= since, cancellationToken),
            await dbContext.NewsSources.MaxAsync(source => source.LastCheckedAt, cancellationToken));
    }

    public async Task<PagedResult<NewsListItemDto>> ListNewsAsync(
        NewsQuery query,
        CancellationToken cancellationToken = default)
    {
        var items = dbContext.NewsItems.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            items = items.Where(item => item.Title.Contains(search));
        }

        // A missing or future publish date falls back to when the story was found.
        var ordered = items
            .OrderByDescending(item => item.PublishedAt < item.DiscoveredAt ? item.PublishedAt : item.DiscoveredAt)
            .ThenBy(item => item.Id);

        var page = query.WatchlistOnly == true
            ? await ToWatchlistPageAsync(ordered, query, cancellationToken)
            : await ToPageAsync(ordered, NewsProjection, query, cancellationToken);

        return page with
        {
            Items = page.Items.Select(item => item with { SourceNames = ReadSourceNames(item.SourceNames, item.SteamAppId) }).ToArray()
        };
    }

    // Names are matched here rather than in SQL, where LIKE is slow and treats characters such as ™ as letters.
    private async Task<PagedResult<NewsListItemDto>> ToWatchlistPageAsync(
        IQueryable<NewsItem> ordered,
        NewsQuery query,
        CancellationToken cancellationToken)
    {
        var entries = await dbContext.WatchlistEntries
            .AsNoTracking()
            .Where(entry => entry.IsActive)
            .Select(entry => new
            {
                Name = entry.Game != null ? entry.Game.Title : entry.Franchise!.Name,
                Aliases = entry.Aliases.Select(alias => alias.Alias).ToList(),
                Topics = entry.ExcludedTopics.Select(topic => topic.Topic).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        var sourceNames = await dbContext.NewsSources
            .ToDictionaryAsync(source => source.Id, source => source.Name, cancellationToken);
        var matcher = new WatchlistMatcher(
            entries.Select(entry => new WatchlistTerms([entry.Name, .. entry.Aliases], entry.Topics)),
            sourceNames);

        var sourceIds = matcher.MatchingSourceIds;
        var sourcesByItem = (await dbContext.NewsItemSources
                .Where(source => sourceIds.Contains(source.NewsSourceId))
                .Select(source => new { source.NewsItemId, source.NewsSourceId })
                .ToListAsync(cancellationToken))
            .ToLookup(source => source.NewsItemId, source => source.NewsSourceId);

        var stories = await ordered.Select(item => new { item.Id, item.Title, item.SteamAppId }).ToListAsync(cancellationToken);
        var matches = stories
            .Where(story => story.SteamAppId is not null || matcher.IsMatch(story.Title, sourcesByItem[story.Id]))
            .Select(story => story.Id)
            .ToList();

        var offset = (long)(query.Page - 1) * query.PageSize;
        var ids = offset >= matches.Count ? [] : matches.Skip((int)offset).Take(query.PageSize).ToList();
        var items = await dbContext.NewsItems
            .AsNoTracking()
            .Where(item => ids.Contains(item.Id))
            .Select(NewsProjection)
            .ToListAsync(cancellationToken);

        return new PagedResult<NewsListItemDto>(
            items.OrderBy(item => ids.IndexOf(item.Id)).ToArray(), query.Page, query.PageSize, matches.Count);
    }

    public async Task<NewsDetailDto?> GetNewsItemAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.NewsItems
            .AsNoTracking()
            .FirstOrDefaultAsync(newsItem => newsItem.Id == id, cancellationToken);
        if (item is null)
        {
            return null;
        }

        var sources = await dbContext.NewsItemSources
            .AsNoTracking()
            .Where(source => source.NewsItemId == id)
            .OrderByDescending(source => source.IsPrimarySource)
            .ThenBy(source => source.NewsSource.Name)
            .ThenBy(source => source.SourceUrl)
            .Select(source => new NewsItemSourceDto(
                source.NewsSource.Name,
                source.SourceUrl,
                source.SourceTitle,
                source.IsPrimarySource,
                source.IsIndependentConfirmation))
            .ToListAsync(cancellationToken);

        return new NewsDetailDto(
            item.Id,
            item.Title,
            item.OriginalUrl,
            item.PublishedAt,
            item.DiscoveredAt,
            ReadSourceNames(sources.Select(source => source.Name), item.SteamAppId),
            item.Description,
            sources);
    }

    private static async Task<PagedResult<TResult>> ToPageAsync<TSource, TResult>(
        IQueryable<TSource> ordered,
        Expression<Func<TSource, TResult>> projection,
        PagedQuery query,
        CancellationToken cancellationToken)
    {
        var totalCount = await ordered.CountAsync(cancellationToken);
        var offset = (long)(query.Page - 1) * query.PageSize;
        IReadOnlyList<TResult> items = offset >= totalCount
            ? []
            : await ordered
                .Skip((int)offset)
                .Take(query.PageSize)
                .Select(projection)
                .ToListAsync(cancellationToken);

        return new PagedResult<TResult>(items, query.Page, query.PageSize, totalCount);
    }

    private static string[] ReadSourceNames(IEnumerable<string> names, int? steamAppId) =>
        steamAppId is null ? names.Distinct().Order(StringComparer.OrdinalIgnoreCase).ToArray() : [SteamSourceName];
}
