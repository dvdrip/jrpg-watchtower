namespace JrpgWatchtower.Application.Interfaces;

public interface IRssDiscoveryService
{
    Task<int> DiscoverAsync(CancellationToken cancellationToken = default);
}
