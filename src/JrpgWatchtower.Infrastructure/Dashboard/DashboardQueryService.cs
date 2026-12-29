using System.Linq.Expressions;
using System.Text.Json;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JrpgWatchtower.Infrastructure.Dashboard;

public sealed class DashboardQueryService(
    JrpgWatchtowerDbContext dbContext,
    ILogger<DashboardQueryService> logger) : IDashboardQueryService
{
    private static readonly Expression<Func<ProcessingJob, JobDto>> JobProjection = job => new JobDto(
        job.Id,
        job.NewsItemId,
        job.NewsItem != null ? job.NewsItem.Title : null,
        job.JobType,
        job.Status,
        job.StartedAt,
        job.CompletedAt,
        job.ErrorMessage);

    private static readonly Expression<Func<Publication, PublicationDto>> PublicationProjection = publication => new PublicationDto(
        publication.Id,
        publication.ArticleId,
        publication.Article.Title,
        publication.Platform,
        publication.Status,
        publication.ExternalUrl,
        publication.PublishedAt,
        publication.LastError);

    private static readonly Expression<Func<NewsItem, NewsListItemDto>> NewsProjection = item => new NewsListItemDto(
        item.Id,
        item.Title,
        item.OriginalUrl,
        item.PublishedAt,
        item.DiscoveredAt,
        item.Category,
        item.RelevanceScore,
        item.VerificationStatus,
        item.ProcessingStatus,
        item.Sources.Select(source => source.NewsSource.Name).ToList());

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var since = DateTimeOffset.UtcNow.AddHours(-24);
        var newsByProcessingStatus = await CountByAsync(
            dbContext.NewsItems.Select(item => item.ProcessingStatus), cancellationToken);

        return new DashboardSummaryDto(
            await dbContext.WatchlistEntries.CountAsync(entry => entry.IsActive, cancellationToken),
            await dbContext.NewsSources.CountAsync(source => source.IsActive, cancellationToken),
            newsByProcessingStatus.Values.Sum(),
            await dbContext.NewsItems.CountAsync(item => item.DiscoveredAt >= since, cancellationToken),
            newsByProcessingStatus,
            await CountByAsync(dbContext.NewsItems.Select(item => item.VerificationStatus), cancellationToken),
            await CountByAsync(dbContext.Articles.Select(article => article.Status), cancellationToken),
            await CountByAsync(dbContext.Publications.Select(publication => publication.Status), cancellationToken),
            await dbContext.NewsSources.MaxAsync(source => source.LastCheckedAt, cancellationToken),
            await NewestFirst(dbContext.ProcessingJobs.Where(job => job.Status == ProcessingJobStatus.Failed))
                .Take(5)
                .Select(JobProjection)
                .ToListAsync(cancellationToken));
    }

    public async Task<PagedResult<NewsListItemDto>> ListNewsAsync(
        NewsQuery query,
        CancellationToken cancellationToken = default)
    {
        var items = dbContext.NewsItems.AsNoTracking();
        if (query.ProcessingStatus is { } processingStatus)
        {
            items = items.Where(item => item.ProcessingStatus == processingStatus);
        }

        if (query.VerificationStatus is { } verificationStatus)
        {
            items = items.Where(item => item.VerificationStatus == verificationStatus);
        }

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
            Items = page.Items.Select(item => item with { SourceNames = DistinctNames(item.SourceNames) }).ToArray()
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

        var stories = await ordered.Select(item => new { item.Id, item.Title }).ToListAsync(cancellationToken);
        var matches = stories
            .Where(story => matcher.IsMatch(story.Title, sourcesByItem[story.Id]))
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
        var report = await dbContext.ResearchReports
            .AsNoTracking()
            .FirstOrDefaultAsync(research => research.NewsItemId == id, cancellationToken);
        var articleId = await dbContext.Articles
            .Where(article => article.NewsItemId == id)
            .Select(article => (Guid?)article.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var jobs = await NewestFirst(dbContext.ProcessingJobs.Where(job => job.NewsItemId == id))
            .Select(JobProjection)
            .ToListAsync(cancellationToken);

        return new NewsDetailDto(
            item.Id,
            item.Title,
            item.OriginalUrl,
            item.PublishedAt,
            item.DiscoveredAt,
            item.Category,
            item.RelevanceScore,
            item.VerificationStatus,
            item.ProcessingStatus,
            DistinctNames(sources.Select(source => source.Name)),
            item.Description,
            sources,
            report is null ? null : ToResearchDto(report),
            articleId,
            jobs);
    }

    public Task<PagedResult<ArticleListItemDto>> ListArticlesAsync(
        ArticleQuery query,
        CancellationToken cancellationToken = default)
    {
        var articles = dbContext.Articles.AsNoTracking();
        if (query.Status is { } status)
        {
            articles = articles.Where(article => article.Status == status);
        }

        // Publications have no creation date; one stuck in Publishing is older than its replacement.
        return ToPageAsync(
            articles.OrderByDescending(article => article.GeneratedAt).ThenBy(article => article.Id),
            article => new ArticleListItemDto(
                article.Id,
                article.NewsItemId,
                article.Title,
                article.Subtitle,
                article.Status,
                article.WritingModel,
                article.GeneratedAt,
                article.Publications.AsQueryable()
                    .OrderByDescending(publication => publication.PublishedAt)
                    .ThenByDescending(publication => publication.Status)
                    .ThenBy(publication => publication.Id)
                    .Select(PublicationProjection)
                    .FirstOrDefault()),
            query,
            cancellationToken);
    }

    public async Task<ArticleDetailDto?> GetArticleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var article = await dbContext.Articles
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (article is null)
        {
            return null;
        }

        var publications = await dbContext.Publications
            .AsNoTracking()
            .Where(publication => publication.ArticleId == id)
            .OrderByDescending(publication => publication.PublishedAt)
            .ThenByDescending(publication => publication.Status)
            .ThenBy(publication => publication.Id)
            .Select(PublicationProjection)
            .ToListAsync(cancellationToken);

        return new ArticleDetailDto(
            article.Id,
            article.NewsItemId,
            article.Title,
            article.Subtitle,
            article.Status,
            article.WritingModel,
            article.GeneratedAt,
            publications.FirstOrDefault(),
            article.BodyMarkdown,
            publications);
    }

    public Task<PagedResult<PublicationDto>> ListPublicationsAsync(
        PublicationQuery query,
        CancellationToken cancellationToken = default)
    {
        var publications = dbContext.Publications.AsNoTracking();
        if (query.Status is { } status)
        {
            publications = publications.Where(publication => publication.Status == status);
        }

        return ToPageAsync(
            publications
                .OrderByDescending(publication => publication.Article.GeneratedAt)
                .ThenBy(publication => publication.ArticleId)
                .ThenByDescending(publication => publication.PublishedAt)
                .ThenByDescending(publication => publication.Status)
                .ThenBy(publication => publication.Id),
            PublicationProjection,
            query,
            cancellationToken);
    }

    public Task<PagedResult<JobDto>> ListJobsAsync(JobQuery query, CancellationToken cancellationToken = default)
    {
        var jobs = dbContext.ProcessingJobs.AsQueryable();
        if (query.JobType is { } jobType)
        {
            jobs = jobs.Where(job => job.JobType == jobType);
        }

        if (query.Status is { } status)
        {
            jobs = jobs.Where(job => job.Status == status);
        }

        return ToPageAsync(NewestFirst(jobs), JobProjection, query, cancellationToken);
    }

    private static IQueryable<ProcessingJob> NewestFirst(IQueryable<ProcessingJob> jobs) =>
        jobs.AsNoTracking().OrderByDescending(job => job.StartedAt).ThenBy(job => job.Id);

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

    private static async Task<IReadOnlyDictionary<TStatus, int>> CountByAsync<TStatus>(
        IQueryable<TStatus> statuses,
        CancellationToken cancellationToken)
        where TStatus : struct, Enum
    {
        var counts = await statuses
            .GroupBy(status => status)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);

        return Enum.GetValues<TStatus>().ToDictionary(status => status, status => counts.GetValueOrDefault(status));
    }

    private static string[] DistinctNames(IEnumerable<string> names) =>
        names.Distinct().Order(StringComparer.OrdinalIgnoreCase).ToArray();

    private NewsResearchDto ToResearchDto(ResearchReport report) => new(
        report.Summary,
        ReadJsonList<ResearchClaimDto>(report.ClaimsJson, nameof(report.ClaimsJson), report.Id)
            .Select(claim => new NewsResearchClaimDto(
                claim.Text ?? string.Empty,
                claim.IsConfirmed,
                (claim.SupportingSourceUrls ?? []).Where(url => url is not null).ToArray()))
            .ToArray(),
        ReadJsonList<ResearchSourceDto>(report.SupportingSourcesJson, nameof(report.SupportingSourcesJson), report.Id)
            .Select(source => new NewsResearchSourceDto(source.Title ?? string.Empty, source.Url ?? string.Empty))
            .ToArray(),
        report.ConfidenceScore,
        report.VerificationStatus,
        report.ResearchCompletedAt);

    private IEnumerable<T> ReadJsonList<T>(string json, string column, Guid reportId)
        where T : class
    {
        try
        {
            return (JsonSerializer.Deserialize<List<T?>>(json) ?? []).OfType<T>();
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Research report {ReportId} has malformed {Column}", reportId, column);
            return [];
        }
    }
}
