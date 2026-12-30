using Hangfire;
using Hangfire.Storage;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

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
            Assert.Equal(5, jobs.Count);
            foreach (var job in jobs)
            {
                manager.Trigger(job.Id);
            }

            var monitoring = storage.GetMonitoringApi();
            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (monitoring.SucceededListCount() < 5 &&
                   monitoring.FailedCount() == 0 &&
                   DateTime.UtcNow < deadline)
            {
                await Task.Delay(200);
            }

            Assert.Equal(0, monitoring.FailedCount());
            Assert.Equal(5, monitoring.SucceededListCount());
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
        var processor = new BlockingProcessor();
        await using var services = new ServiceCollection()
            .AddSingleton<IPublishingProcessor>(processor)
            .BuildServiceProvider();
        var jobs = new RecurringJobs(storage, services, NullLogger<RecurringJobs>.Instance);

        var first = jobs.PublishArticlesAsync(CancellationToken.None);
        Assert.Equal(1, processor.Runs);
        await jobs.PublishArticlesAsync(CancellationToken.None);
        Assert.Equal(1, processor.Runs);

        processor.Release.SetResult();
        await first;
        await jobs.PublishArticlesAsync(CancellationToken.None);
        Assert.Equal(2, processor.Runs);
    }

    private IHost BuildHost() => WorkerHost.Build(
    [
        $"--ConnectionStrings:JrpgWatchtower={Database.ConnectionString}",
        "--Gemini:ApiKey=",
        "--OpenAI:ApiKey=",
        "--Substack:NewPostUrl=",
        "--Steam:WishlistId="
    ]);

    private sealed class BlockingProcessor : IPublishingProcessor
    {
        public int Runs { get; private set; }
        public TaskCompletionSource Release { get; } = new();

        public Task ProcessPendingAsync(CancellationToken cancellationToken)
        {
            Runs++;
            return Release.Task;
        }
    }
}
