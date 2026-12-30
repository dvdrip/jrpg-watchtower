using Hangfire;
using Hangfire.Common;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Worker;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.UnitTests.Worker;

public class WorkerHostTests
{
    [Fact]
    public void Build_CanResolveEveryJobDependency()
    {
        // Development turns on service provider validation. Nothing here connects to the database.
        using var host = WorkerHost.Build(
        [
            "--environment=Development",
            "--ConnectionStrings:JrpgWatchtower=Server=unused.invalid;Database=unused"
        ]);
        using var scope = host.Services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IRssDiscoveryService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<INewsProcessingService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IPublishingProcessor>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IUpcomingGamesService>());
    }

    [Fact]
    public void RegisterRecurringJobs_UsesTheManagerFromTheContainer()
    {
        var manager = new RecordingJobManager();
        using var services = new ServiceCollection()
            .AddSingleton<IRecurringJobManager>(manager)
            .BuildServiceProvider();

        WorkerHost.RegisterRecurringJobs(services);

        Assert.Equal(["news-processing", "released-games", "rss-discovery", "substack-publishing", "upcoming-games"], manager.JobIds.Order());
    }

    private sealed class RecordingJobManager : IRecurringJobManager
    {
        public List<string> JobIds { get; } = [];

        public void AddOrUpdate(string recurringJobId, Job job, string cronExpression, RecurringJobOptions options) =>
            JobIds.Add(recurringJobId);

        public void Trigger(string recurringJobId) => throw new NotSupportedException();

        public void RemoveIfExists(string recurringJobId) => throw new NotSupportedException();
    }
}
