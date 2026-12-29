using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Core.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

public class RssDiscoveryServiceTests : PipelineTest
{
    [SqlFact]
    public async Task CallerCancellationStopsTheRun()
    {
        await SeedAsync(Source("a"), Source("b"));
        using var cancellation = new CancellationTokenSource();
        var provider = new StubProvider(cancellation.Cancel);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(provider, cancellation.Token));

        Assert.Equal(1, provider.Calls);
    }

    [SqlFact]
    public async Task TimeoutOfOneSourceDoesNotStopTheOthers()
    {
        await SeedAsync(Source("a"), Source("b"));
        var provider = new StubProvider(() => { });

        await RunAsync(provider, CancellationToken.None);

        Assert.Equal(2, provider.Calls);
    }

    private Task RunAsync(StubProvider provider, CancellationToken token) =>
        RunAsync<IRssDiscoveryService>(
            [],
            services => services.AddSingleton<INewsSourceProvider>(provider),
            service => service.DiscoverAsync(token));

    private static NewsSource Source(string name) => new()
    {
        Name = name,
        WebsiteUrl = $"https://{name}.test",
        FeedUrl = $"https://{name}.test/feed"
    };

    private sealed class StubProvider(Action onRetrieve) : INewsSourceProvider
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyCollection<DiscoveredNewsDto>> RetrieveAsync(
            Guid newsSourceId, string feedUrl, CancellationToken cancellationToken)
        {
            Calls++;
            onRetrieve();
            throw new TaskCanceledException();
        }
    }
}
