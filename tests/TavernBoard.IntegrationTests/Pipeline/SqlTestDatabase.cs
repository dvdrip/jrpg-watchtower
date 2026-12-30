using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TavernBoard.Infrastructure.Persistence;

namespace TavernBoard.IntegrationTests.Pipeline;

public sealed class SqlTestDatabase : IAsyncLifetime
{
    public static string? ServerConnectionString { get; } =
        Environment.GetEnvironmentVariable("TAVERN_TEST_CONNECTION") is { Length: > 0 } configured
            ? configured
            : OperatingSystem.IsWindows()
                ? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"
                : null;

    public string ConnectionString { get; } = ServerConnectionString is null
        ? string.Empty
        : new SqlConnectionStringBuilder(ServerConnectionString)
        {
            InitialCatalog = $"TavernBoard_Test_{Guid.NewGuid():N}"
        }.ConnectionString;

    public TavernBoardDbContext CreateContext() => new(
        new DbContextOptionsBuilder<TavernBoardDbContext>().UseSqlServer(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        if (ServerConnectionString is not null)
        {
            await using var context = CreateContext();
            await context.Database.MigrateAsync();
        }
    }

    public async Task DisposeAsync()
    {
        if (ServerConnectionString is not null)
        {
            await using var context = CreateContext();
            await context.Database.EnsureDeletedAsync();
        }
    }
}
