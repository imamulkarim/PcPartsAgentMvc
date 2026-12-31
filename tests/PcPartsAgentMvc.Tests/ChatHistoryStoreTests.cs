using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.AI.Memory;
using PcPartsAgentMvc.Web.Data;

namespace PcPartsAgentMvc.Tests;

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CHAT_HISTORY_TEST_CONNECTION")))
        {
            Skip = "Set CHAT_HISTORY_TEST_CONNECTION to a PostgreSQL test database to run chat history integration tests.";
        }
    }
}

[CollectionDefinition("PostgreSQL chat history", DisableParallelization = true)]
public sealed class PostgreSqlChatHistoryCollection
{
}

[Collection("PostgreSQL chat history")]
public sealed class ChatHistoryStoreTests
{
    private static DbContextOptions<AppDbContext> CreateOptions() =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(
                Environment.GetEnvironmentVariable("CHAT_HISTORY_TEST_CONNECTION"),
                npgsql => npgsql.UseVector())
            .Options;

    private static async Task<(AppDbContext Context, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction Transaction)> CreateDatabaseScopeAsync()
    {
        var context = new AppDbContext(CreateOptions());
        await context.Database.MigrateAsync();
        var transaction = await context.Database.BeginTransactionAsync();
        return (context, transaction);
    }

    [PostgreSqlFact]
    public async Task CreateSessionAsync_StoresSessionStateSeparatelyFromTurns()
    {
        var (context, transaction) = await CreateDatabaseScopeAsync();
        await using (context)
        await using (transaction)
        {
            var store = new ChatHistoryStore(context);
            var session = await store.CreateSessionAsync(CancellationToken.None);

            Assert.NotEqual(Guid.Empty, session.SessionKey);
            Assert.Equal("New Chat", session.Title);
            Assert.Equal("{}", session.StateJson);
            Assert.Empty(await store.GetTurnsAsync(session.Id, CancellationToken.None));
        }
    }

    [PostgreSqlFact]
    public async Task GetTurnsAsync_ReturnsTurnsInCreationOrder()
    {
        var (context, transaction) = await CreateDatabaseScopeAsync();
        await using (context)
        await using (transaction)
        {
            var store = new ChatHistoryStore(context);
            var session = await store.CreateSessionAsync(CancellationToken.None);
            var first = await store.AppendTurnAsync(session.Id, "user", "first", "User", CancellationToken.None);
            var second = await store.AppendTurnAsync(session.Id, "assistant", "second", "Internal", CancellationToken.None);

            var turns = await store.GetTurnsAsync(session.Id, CancellationToken.None);

            Assert.Equal(new[] { first.Id, second.Id }, turns.Select(turn => turn.Id));
        }
    }

    [PostgreSqlFact]
    public async Task GetTurnsAsync_KeepsSessionTranscriptsIsolated()
    {
        var (context, transaction) = await CreateDatabaseScopeAsync();
        await using (context)
        await using (transaction)
        {
            var store = new ChatHistoryStore(context);
            var first = await store.CreateSessionAsync(CancellationToken.None);
            var second = await store.CreateSessionAsync(CancellationToken.None);
            await store.AppendTurnAsync(first.Id, "user", "only in first", "User", CancellationToken.None);
            await store.AppendTurnAsync(second.Id, "user", "only in second", "User", CancellationToken.None);

            var firstTurns = await store.GetTurnsAsync(first.Id, CancellationToken.None);
            var secondTurns = await store.GetTurnsAsync(second.Id, CancellationToken.None);

            Assert.Equal("only in first", Assert.Single(firstTurns).Content);
            Assert.Equal("only in second", Assert.Single(secondTurns).Content);
        }
    }

    [PostgreSqlFact]
    public async Task AppendTurnAsync_FirstUserPromptGeneratesSessionTitle()
    {
        var (context, transaction) = await CreateDatabaseScopeAsync();
        await using (context)
        await using (transaction)
        {
            var store = new ChatHistoryStore(context);
            var session = await store.CreateSessionAsync(CancellationToken.None);
            var prompt = string.Join(' ', Enumerable.Repeat("PcParts order status", 8));

            await store.AppendTurnAsync(session.Id, "user", prompt, "User", CancellationToken.None);

            Assert.Equal(prompt[..117] + "...", session.Title);
            Assert.Equal(120, ChatHistoryStore.CreateTitle(prompt).Length);
        }
    }
}
