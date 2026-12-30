using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TavernBoard.Api.Controllers;
using TavernBoard.Infrastructure.Persistence;

namespace TavernBoard.IntegrationTests;

// The worker has a Program class too, so an API controller stands in for it.
public sealed class ApiFixture : WebApplicationFactory<NewsController>, IAsyncLifetime
{
    private const string DefaultConnection =
        @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

    private readonly string databaseName = $"TavernBoard_Test_{Guid.NewGuid():N}";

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

    public async Task UseDbAsync(Func<TavernBoardDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TavernBoardDbContext>();
        if (db.Database.GetDbConnection().Database != databaseName)
        {
            throw new InvalidOperationException("The API is not connected to the test database.");
        }

        await action(db);
    }

    public async Task<T> QueryDbAsync<T>(Func<TavernBoardDbContext, Task<T>> query)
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
        var baseConnection = Environment.GetEnvironmentVariable("TAVERN_TEST_CONNECTION");
        var connection = new SqlConnectionStringBuilder(
            string.IsNullOrWhiteSpace(baseConnection) ? DefaultConnection : baseConnection)
        {
            InitialCatalog = databaseName
        };
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:TavernBoard", connection.ConnectionString);
    }

    private Task DropDatabaseAsync() => UseDbAsync(db => db.Database.EnsureDeletedAsync());
}
