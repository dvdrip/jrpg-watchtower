using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface IUpcomingGamesService
{
    Task<IReadOnlyList<UpcomingGameDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<bool> SetHiddenAsync(Guid id, bool isHidden, CancellationToken cancellationToken = default);

    Task RefreshAsync(CancellationToken cancellationToken = default);
}
