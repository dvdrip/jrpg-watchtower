using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IWatchlistService
{
    Task<IReadOnlyList<WatchlistEntryDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<WatchlistEntryDto> CreateAsync(
        CreateWatchlistEntryRequest request,
        CancellationToken cancellationToken = default);

    Task<WatchlistEntryDto?> UpdateAsync(
        Guid id,
        UpdateWatchlistEntryRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
