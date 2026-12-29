using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IDashboardQueryService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<NewsListItemDto>> ListNewsAsync(NewsQuery query, CancellationToken cancellationToken = default);
    Task<NewsDetailDto?> GetNewsItemAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<ArticleListItemDto>> ListArticlesAsync(ArticleQuery query, CancellationToken cancellationToken = default);
    Task<ArticleDetailDto?> GetArticleAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<PublicationDto>> ListPublicationsAsync(PublicationQuery query, CancellationToken cancellationToken = default);
    Task<PagedResult<JobDto>> ListJobsAsync(JobQuery query, CancellationToken cancellationToken = default);
}
