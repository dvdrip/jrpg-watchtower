using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface INewsSourceService
{
    Task<IReadOnlyList<NewsSourceDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<NewsSourceDto> CreateAsync(
        CreateNewsSourceRequest request,
        CancellationToken cancellationToken = default);

    Task<NewsSourceDto?> UpdateAsync(
        Guid id,
        UpdateNewsSourceRequest request,
        CancellationToken cancellationToken = default);
}
