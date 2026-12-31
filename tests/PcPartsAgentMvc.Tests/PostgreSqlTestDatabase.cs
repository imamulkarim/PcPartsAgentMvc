using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PcPartsAgentMvc.Web.Data;

namespace PcPartsAgentMvc.Tests;

internal static class PostgreSqlTestDatabase
{
    public static async Task<(AppDbContext Context, IDbContextTransaction Transaction)> OpenScopeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("CHAT_HISTORY_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set CHAT_HISTORY_TEST_CONNECTION to a PostgreSQL test database.");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseVector())
            .Options;
        var context = new AppDbContext(options);
        await context.Database.MigrateAsync();
        var transaction = await context.Database.BeginTransactionAsync();
        return (context, transaction);
    }
}
