using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TavernBoard.Application.Interfaces;
using TavernBoard.Worker;

namespace TavernBoard.IntegrationTests.Pipeline;

public class WorkerTests : PipelineTest
{
    [SqlFact]
    public async Task StartsAndRunsEveryRecurringJob()
    {
        using var host = BuildHost();
        WorkerHost.RegisterRecurringJobs(host.Services);
        await host.StartAsync();
        try
        {
            var storage = host.Services.GetRequiredService<JobStorage>();
            var manager = host.Services.GetRequiredService<IRecurringJobManager>();
            using var connection = storage.GetConnection();
            var jobs = connection.GetRecurringJobs();
            Assert.Equal(3, jobs.Count);
            foreach (var job in jobs)
            {
                manager.Trigger(job.Id);
            }

            var monitoring = storage.GetMonitoringApi();
            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (monitoring.SucceededListCount() < 3 &&
                   monitoring.FailedCount() == 0 &&
                   DateTime.UtcNow < deadline)
            {
                await Task.Delay(200);
            }

            Assert.Equal(0, monitoring.FailedCount());
            Assert.Equal(3, monitoring.SucceededListCount());
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [SqlFact]
    public async Task OverlappingRunIsSkipped()
    {
        using var host = BuildHost();
        var storage = host.Services.GetRequiredService<JobStorage>();
        var discovery = new BlockingService();
        await using var services = new ServiceCollection()
            .AddSingleton<IRssDiscoveryService>(discovery)
            .BuildServiceProvider();
        var jobs = new RecurringJobs(storage, services, NullLogger<RecurringJobs>.Instance);

        var first = jobs.DiscoverNewsAsync(CancellationToken.None);
        Assert.Equal(1, discovery.Runs);
        await jobs.DiscoverNewsAsync(CancellationToken.None);
        Assert.Equal(1, discovery.Runs);

        discovery.Release.SetResult(0);
        await first;
        await jobs.DiscoverNewsAsync(CancellationToken.None);
        Assert.Equal(2, discovery.Runs);
    }

    private IHost BuildHost() => WorkerHost.Build(
    [
        $"--ConnectionStrings:TavernBoard={Database.ConnectionString}",
        "--Steam:WishlistId="
    ]);

    private sealed class BlockingService : IRssDiscoveryService
    {
        public int Runs { get; private set; }
        public TaskCompletionSource<int> Release { get; } = new();

        public Task<int> DiscoverAsync(CancellationToken cancellationToken = default)
        {
            Runs++;
            return Release.Task;
        }
    }
}
