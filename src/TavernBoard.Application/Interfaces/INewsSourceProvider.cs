using TavernBoard.Application.DTOs;

namespace TavernBoard.Application.Interfaces;

public interface INewsSourceProvider
{
    Task<IReadOnlyCollection<DiscoveredNewsDto>> RetrieveAsync(
        Guid newsSourceId,
        string feedUrl,
        CancellationToken cancellationToken = default);
}
