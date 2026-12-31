using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface IDashboardQueryService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<NewsListItemDto>> ListNewsAsync(NewsQuery query, CancellationToken cancellationToken = default);
    Task<NewsDetailDto?> GetNewsItemAsync(Guid id, CancellationToken cancellationToken = default);
}
