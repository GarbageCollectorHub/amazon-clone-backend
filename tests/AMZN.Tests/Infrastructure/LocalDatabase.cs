using AMZN.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AMZN.Tests.Infrastructure;

internal static class LocalDatabase
{
    public static string? SkipReason { get; } = Environment.GetEnvironmentVariable("AMZN_TEST_LOCALDB") == "1"
        ? null
        : "Set AMZN_TEST_LOCALDB=1 to run SQL Server LocalDB tests.";

    // Строку подключения приложения не читаем: каждый тест работает только со своей временной БД.
    public static async Task RunAsync(Func<DataContext, Task> test)
    {
        string connection = $@"Server=(localdb)\MSSQLLocalDB;Database=AmznTest_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True;";
        var options = new DbContextOptionsBuilder<DataContext>().UseSqlServer(connection).Options;
        await using var db = new DataContext(options);
        try
        {
            await db.Database.MigrateAsync();
            await test(db);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
