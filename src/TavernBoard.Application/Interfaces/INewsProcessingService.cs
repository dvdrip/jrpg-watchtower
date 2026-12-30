namespace TavernBoard.Application.Interfaces;

public interface INewsProcessingService
{
    Task ProcessPendingAsync(CancellationToken cancellationToken = default);
}
