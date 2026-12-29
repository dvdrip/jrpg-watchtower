using JrpgWatchtower.Application.DTOs;

namespace JrpgWatchtower.Application.Interfaces;

public interface INewsSourceProvider
{
    Task<IReadOnlyCollection<DiscoveredNewsDto>> RetrieveAsync(
        Guid newsSourceId,
        string feedUrl,
        CancellationToken cancellationToken = default);
}
