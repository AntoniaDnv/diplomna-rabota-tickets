namespace QueuEase.Tests.Database;

// A test that needs a real SQL Server. The in-memory providers ignore RowVersion, filtered indexes
// and CHECK constraints, and these are exactly the things we want to test.
//
// The server comes from the environment variable QUEUEASE_TEST_SQL (GitHub Actions sets it);
// on Windows it is LocalDB. On another computer without the variable the test is skipped.
public sealed class DatabaseFactAttribute : FactAttribute
{
    public static readonly string? Server = Environment.GetEnvironmentVariable("QUEUEASE_TEST_SQL")
        ?? (OperatingSystem.IsWindows() ? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True" : null);

    public DatabaseFactAttribute()
    {
        if (Server == null)
        {
            Skip = "Няма SQL Server: задайте променливата QUEUEASE_TEST_SQL.";
        }
    }
}
