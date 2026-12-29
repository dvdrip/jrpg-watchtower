namespace JrpgWatchtower.IntegrationTests.Pipeline;

public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute()
    {
        if (SqlTestDatabase.ServerConnectionString is null)
        {
            Skip = "Set JRPG_TEST_CONNECTION to a SQL Server connection string to run this test.";
        }
    }
}
