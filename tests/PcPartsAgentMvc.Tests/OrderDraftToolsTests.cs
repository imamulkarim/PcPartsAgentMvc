using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.AI.Memory;
using PcPartsAgentMvc.Web.AI.Tools;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Tests;

[Collection("PostgreSQL chat history")]
public sealed class OrderDraftToolsTests
{
    [PostgreSqlFact]
    public async Task PrepareOrderDraftAsync_ComputesServerSideTotalsAndStoresStateOutsideTranscript()
    {
        var (context, transaction) = await PostgreSqlTestDatabase.OpenScopeAsync();
        await using (context)
        await using (transaction)
        {
            var session = await CreateSessionAsync(context);
            var part = await CreatePartAsync(context, 10.25m, 5);
            var sessionContext = new ChatSessionContext();
            sessionContext.SetCurrentSession(session);
            var tools = new OrderDraftTools(context, sessionContext);

            var result = await tools.PrepareOrderDraftAsync(
                "Riley Customer",
                "riley@example.com",
                [new OrderDraftItemInput(Sku: part.Sku, Quantity: 2), new OrderDraftItemInput(ComputerPartId: part.Id, Quantity: 1)],
                CancellationToken.None);

            Assert.True(result.ReadyForConfirmation);
            var draftLine = Assert.Single(result.Items);
            Assert.Equal(3, draftLine.Quantity);
            Assert.Equal(30.75m, result.TotalAmount);
            Assert.Equal(0m, result.DiscountAmount);
            Assert.Equal(3.69m, result.VatAmount);
            Assert.Equal(34.44m, result.NetAmount);
            Assert.Empty(await context.ChatTurns.Where(turn => turn.ChatSessionId == session.Id).ToListAsync());
            using var state = JsonDocument.Parse(session.StateJson);
            Assert.True(state.RootElement.TryGetProperty(nameof(PendingOrderDraft), out _));
        }
    }

    [PostgreSqlFact]
    public async Task PrepareOrderDraftAsync_ReportsMissingRequiredFields()
    {
        var (context, transaction) = await PostgreSqlTestDatabase.OpenScopeAsync();
        await using (context)
        await using (transaction)
        {
            var session = await CreateSessionAsync(context);
            var sessionContext = new ChatSessionContext();
            sessionContext.SetCurrentSession(session);
            var tools = new OrderDraftTools(context, sessionContext);

            var result = await tools.PrepareOrderDraftAsync(string.Empty, string.Empty, [], CancellationToken.None);

            Assert.False(result.ReadyForConfirmation);
            Assert.Contains("customer name", result.MissingFields);
            Assert.Contains("customer email", result.MissingFields);
            Assert.Contains("at least one order item", result.MissingFields);
            Assert.Empty(result.ValidationErrors);
        }
    }

    [PostgreSqlFact]
    public async Task ConfirmCreateOrderAsync_RequiresPendingDraftAndExplicitConfirmation()
    {
        var (context, transaction) = await PostgreSqlTestDatabase.OpenScopeAsync();
        await using (context)
        await using (transaction)
        {
            var session = await CreateSessionAsync(context);
            var part = await CreatePartAsync(context, 25m, 4);
            var sessionContext = new ChatSessionContext();
            sessionContext.SetCurrentSession(session);
            var tools = new OrderDraftTools(context, sessionContext);
            var before = await context.Orders.CountAsync();

            var noDraft = await tools.ConfirmCreateOrderAsync(session.SessionKey.ToString("D"), true, CancellationToken.None);
            Assert.False(noDraft.Created);
            Assert.Equal(before, await context.Orders.CountAsync());

            await tools.PrepareOrderDraftAsync(
                "Riley Customer",
                "riley@example.com",
                [new OrderDraftItemInput(Sku: part.Sku, Quantity: 2)],
                CancellationToken.None);
            var declined = await tools.ConfirmCreateOrderAsync(session.SessionKey.ToString("D"), false, CancellationToken.None);

            Assert.False(declined.Created);
            Assert.True(declined.Canceled);
            Assert.Equal(before, await context.Orders.CountAsync());
            using var state = JsonDocument.Parse(session.StateJson);
            Assert.False(state.RootElement.TryGetProperty(nameof(PendingOrderDraft), out _));
        }
    }

    [PostgreSqlFact]
    public async Task ConfirmCreateOrderAsync_CreatesSnapshotAndDecrementsStockOnlyAfterConfirmation()
    {
        var (context, transaction) = await PostgreSqlTestDatabase.OpenScopeAsync();
        await using (context)
        await using (transaction)
        {
            var session = await CreateSessionAsync(context);
            var part = await CreatePartAsync(context, 15m, 5);
            var sessionContext = new ChatSessionContext();
            sessionContext.SetCurrentSession(session);
            var tools = new OrderDraftTools(context, sessionContext);
            var before = await context.Orders.CountAsync();
            await tools.PrepareOrderDraftAsync(
                "Riley Customer",
                "riley@example.com",
                [new OrderDraftItemInput(Sku: part.Sku, Quantity: 2)],
                CancellationToken.None);

            var result = await tools.ConfirmCreateOrderAsync(session.SessionKey.ToString("D"), true, CancellationToken.None);
            var created = await context.Orders.AsNoTracking().Include(order => order.Details).SingleAsync(order => order.OrderNo == result.OrderNo);
            await context.Entry(part).ReloadAsync();

            Assert.True(result.Created);
            Assert.False(result.ReadyForConfirmation);
            Assert.Equal(before + 1, await context.Orders.CountAsync());
            Assert.Equal(3, part.StockQty);
            Assert.Equal(30m, created.TotalAmount);
            Assert.Equal(0m, created.DiscountAmount);
            Assert.Equal(3.6m, created.VatAmount);
            Assert.Equal(33.6m, created.NetAmount);
            var detail = Assert.Single(created.Details);
            Assert.Equal(part.Sku, detail.SkuSnapshot);
            Assert.Equal(part.Name, detail.ItemNameSnapshot);
            Assert.Equal(2, detail.Quantity);
            Assert.Equal(part.UnitPrice, detail.UnitPriceSnapshot);
            using var state = JsonDocument.Parse(session.StateJson);
            Assert.False(state.RootElement.TryGetProperty(nameof(PendingOrderDraft), out _));
        }
    }

    private static async Task<ChatSession> CreateSessionAsync(AppDbContext context)
    {
        var now = DateTimeOffset.UtcNow;
        var session = new ChatSession
        {
            SessionKey = Guid.NewGuid(),
            Title = "New Chat",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            StateJson = "{}"
        };
        context.ChatSessions.Add(session);
        await context.SaveChangesAsync();
        return session;
    }

    private static async Task<ComputerPart> CreatePartAsync(AppDbContext context, decimal price, int stock)
    {
        var part = new ComputerPart
        {
            Sku = $"TEST-DRAFT-{Guid.NewGuid():N}",
            Name = "Draft test part",
            UnitPrice = price,
            StockQty = stock,
            IsActive = true
        };
        context.ComputerParts.Add(part);
        await context.SaveChangesAsync();
        return part;
    }
}
