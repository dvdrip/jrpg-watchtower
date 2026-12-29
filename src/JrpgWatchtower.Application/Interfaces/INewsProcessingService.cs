namespace JrpgWatchtower.Application.Interfaces;

public interface INewsProcessingService
{
    Task ProcessPendingAsync(CancellationToken cancellationToken = default);
}
