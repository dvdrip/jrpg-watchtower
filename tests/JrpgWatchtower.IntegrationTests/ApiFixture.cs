using JrpgWatchtower.Api.Controllers;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.IntegrationTests;

// The worker has a Program class too, so an API controller stands in for it.
public sealed class ApiFixture : WebApplicationFactory<NewsController>, IAsyncLifetime
{
    private const string DefaultConnection =
        @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

    private readonly string databaseName = $"JrpgWatchtower_Test_{Guid.NewGuid():N}";

    public async Task InitializeAsync()
    {
        try
        {
            await UseDbAsync(db => db.Database.MigrateAsync());
        }
        catch
        {
            await DropDatabaseAsync();
            throw;
        }
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DropDatabaseAsync();
        await DisposeAsync();
    }

    public async Task UseDbAsync(Func<JrpgWatchtowerDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JrpgWatchtowerDbContext>();
        if (db.Database.GetDbConnection().Database != databaseName)
        {
            throw new InvalidOperationException("The API is not connected to the test database.");
        }

        await action(db);
    }

    public async Task<T> QueryDbAsync<T>(Func<JrpgWatchtowerDbContext, Task<T>> query)
    {
        T result = default!;
        await UseDbAsync(async db => result = await query(db));
        return result;
    }

    public Task SeedAsync(params object[] entities) => UseDbAsync(async db =>
    {
        db.AddRange(entities);
        await db.SaveChangesAsync();
    });

    public Task ClearAsync() => UseDbAsync(async db =>
    {
        await db.ProcessingJobs.ExecuteDeleteAsync();
        await db.NewsItems.ExecuteDeleteAsync();
        await db.NewsSources.ExecuteDeleteAsync();
        await db.WatchlistEntries.ExecuteDeleteAsync();
        await db.Games.ExecuteDeleteAsync();
        await db.Franchises.ExecuteDeleteAsync();
        await db.UpcomingGames.ExecuteDeleteAsync();
    });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var baseConnection = Environment.GetEnvironmentVariable("JRPG_TEST_CONNECTION");
        var connection = new SqlConnectionStringBuilder(
            string.IsNullOrWhiteSpace(baseConnection) ? DefaultConnection : baseConnection)
        {
            InitialCatalog = databaseName
        };
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:JrpgWatchtower", connection.ConnectionString);
    }

    private Task DropDatabaseAsync() => UseDbAsync(db => db.Database.EnsureDeletedAsync());
}
