using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface IReleasedGamesService
{
    Task<IReadOnlyList<ReleasedGameDto>> ListAsync(CancellationToken cancellationToken = default);

    Task RefreshAsync(CancellationToken cancellationToken = default);
}
