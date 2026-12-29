using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace JrpgWatchtower.IntegrationTests.Pipeline;

public sealed class SqlTestDatabase : IAsyncLifetime
{
    public static string? ServerConnectionString { get; } =
        Environment.GetEnvironmentVariable("JRPG_TEST_CONNECTION") is { Length: > 0 } configured
            ? configured
            : OperatingSystem.IsWindows()
                ? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"
                : null;

    public string ConnectionString { get; } = ServerConnectionString is null
        ? string.Empty
        : new SqlConnectionStringBuilder(ServerConnectionString)
        {
            InitialCatalog = $"JrpgWatchtower_Test_{Guid.NewGuid():N}"
        }.ConnectionString;

    public JrpgWatchtowerDbContext CreateContext() => new(
        new DbContextOptionsBuilder<JrpgWatchtowerDbContext>().UseSqlServer(ConnectionString).Options);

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
