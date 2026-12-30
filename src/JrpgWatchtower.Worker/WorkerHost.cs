using Hangfire;
using JrpgWatchtower.Infrastructure;

namespace JrpgWatchtower.Worker;

public static class WorkerHost
{
    public static IHost Build(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        var hangfireConnectionString = builder.Configuration.GetConnectionString("JrpgWatchtower")
            ?? throw new InvalidOperationException("ConnectionStrings:JrpgWatchtower is required.");

        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddHangfire(configuration => configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(hangfireConnectionString));
        builder.Services.AddHangfireServer();
        builder.Services.AddScoped<RecurringJobs>();

        return builder.Build();
    }

    public static void RegisterRecurringJobs(IServiceProvider services)
    {
        var manager = services.GetRequiredService<IRecurringJobManager>();
        manager.AddOrUpdate<RecurringJobs>(
            "rss-discovery",
            jobs => jobs.DiscoverNewsAsync(CancellationToken.None),
            "*/30 * * * *");
        manager.AddOrUpdate<RecurringJobs>(
            "news-processing",
            jobs => jobs.ProcessNewsAsync(CancellationToken.None),
            "*/10 * * * *");
        manager.AddOrUpdate<RecurringJobs>(
            "substack-publishing",
            jobs => jobs.PublishArticlesAsync(CancellationToken.None),
            "*/15 * * * *");
        manager.AddOrUpdate<RecurringJobs>(
            "upcoming-games",
            jobs => jobs.RefreshUpcomingGamesAsync(CancellationToken.None),
            "5 * * * *");
        manager.AddOrUpdate<RecurringJobs>(
            "released-games",
            jobs => jobs.RefreshReleasedGamesAsync(CancellationToken.None),
            "35 */6 * * *");
    }
}
