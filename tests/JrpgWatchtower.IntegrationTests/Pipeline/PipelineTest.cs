using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Core.Enums;
using JrpgWatchtower.Infrastructure;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

// xUnit creates an instance per test, so every test gets its own database.
public abstract class PipelineTest : IAsyncLifetime
{
    protected SqlTestDatabase Database { get; } = new();

    public Task InitializeAsync() => Database.InitializeAsync();

    public Task DisposeAsync() => Database.DisposeAsync();

    protected async Task RunAsync<TService>(
        Dictionary<string, string?> settings,
        Action<IServiceCollection> replaceServices,
        Func<TService, Task> run)
        where TService : notnull
    {
        settings["ConnectionStrings:JrpgWatchtower"] = Database.ConnectionString;
        var services = new ServiceCollection().AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        replaceServices(services);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await run(scope.ServiceProvider.GetRequiredService<TService>());
    }

    protected async Task SeedAsync(params object[] entities)
    {
        await using var context = Database.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    protected async Task<T> QueryAsync<T>(Func<JrpgWatchtowerDbContext, Task<T>> query)
    {
        await using var context = Database.CreateContext();
        return await query(context);
    }

    protected static NewsItem NewsItem(
        ProcessingStatus status,
        VerificationStatus verification = VerificationStatus.Pending)
    {
        var id = Guid.NewGuid();
        return new NewsItem
        {
            Id = id,
            Title = $"Story {id}",
            OriginalUrl = $"https://publisher.test/{id}",
            NormalizedUrl = $"https://publisher.test/{id}",
            ContentHash = id.ToString("N"),
            RelevanceScore = 90,
            ProcessingStatus = status,
            VerificationStatus = verification
        };
    }
}
