namespace JrpgWatchtower.IntegrationTests.Pipeline;

public sealed class SqlTheoryAttribute : TheoryAttribute
{
    public SqlTheoryAttribute()
    {
        if (SqlTestDatabase.ServerConnectionString is null)
        {
            Skip = "Set JRPG_TEST_CONNECTION to a SQL Server connection string to run this test.";
        }
    }
}
