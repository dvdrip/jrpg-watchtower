using Hangfire;
using Hangfire.Storage;
using JrpgWatchtower.Application.Interfaces;

namespace JrpgWatchtower.Worker;

// The schedule is the retry.
[AutomaticRetry(Attempts = 0)]
public sealed class RecurringJobs(
    JobStorage storage,
    IServiceProvider services,
    ILogger<RecurringJobs> logger)
{
    public Task DiscoverNewsAsync(CancellationToken cancellationToken) =>
        RunExclusiveAsync("rss-discovery", () =>
            services.GetRequiredService<IRssDiscoveryService>().DiscoverAsync(cancellationToken));

    public Task ProcessNewsAsync(CancellationToken cancellationToken) =>
        RunExclusiveAsync("news-processing", () =>
            services.GetRequiredService<INewsProcessingService>().ProcessPendingAsync(cancellationToken));

    public Task PublishArticlesAsync(CancellationToken cancellationToken) =>
        RunExclusiveAsync("substack-publishing", () =>
            services.GetRequiredService<IPublishingProcessor>().ProcessPendingAsync(cancellationToken));

    public Task RefreshUpcomingGamesAsync(CancellationToken cancellationToken) =>
        RunExclusiveAsync("upcoming-games", () =>
            services.GetRequiredService<IUpcomingGamesService>().RefreshAsync(cancellationToken));

    // The processors treat half-finished work as interrupted, so two runs must never overlap.
    private async Task RunExclusiveAsync(string jobName, Func<Task> run)
    {
        using var connection = storage.GetConnection();
        IDisposable jobLock;
        try
        {
            jobLock = connection.AcquireDistributedLock($"jrpg-watchtower:{jobName}", TimeSpan.Zero);
        }
        catch (DistributedLockTimeoutException)
        {
            logger.LogWarning("Skipping {JobName}: the previous run is still active.", jobName);
            return;
        }

        using (jobLock)
        {
            await run();
        }
    }
}
