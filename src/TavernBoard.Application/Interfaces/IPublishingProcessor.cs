namespace TavernBoard.Application.Interfaces;

public interface IPublishingProcessor
{
    Task ProcessPendingAsync(CancellationToken cancellationToken = default);
}
