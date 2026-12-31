using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.AI.Memory;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Web.AI.Tools;

public sealed class OrderDraftTools(AppDbContext dbContext, ChatSessionContext sessionContext)
{
    private const int MaximumDraftItems = 25;
    private const decimal VatRate = 0.12m;
    private const string PendingDraftKey = nameof(PendingOrderDraft);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.General);
    private readonly AppDbContext _dbContext = dbContext;
    private readonly ChatSessionContext _sessionContext = sessionContext;

    [Description("Prepare or update a pending order draft for the current chat. Validate every part against the active PostgreSQL catalog, calculate all prices server-side, save the draft in ChatSession.StateJson, and return missing fields or a total that must be explicitly confirmed before creation.")]
    public async Task<OrderDraftToolResult> PrepareOrderDraftAsync(
        [Description("Customer name. Leave blank if not provided so the agent can ask for it.")] string customerName,
        [Description("Customer email. Leave blank if not provided so the agent can ask for it.")] string customerEmail,
        [Description("Requested items using a catalog SKU or ComputerPartId and a positive quantity.")] IReadOnlyList<OrderDraftItemInput> items,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        var session = await GetCurrentSessionAsync(cancellationToken)
            ?? throw new InvalidOperationException("The active chat session was not found.");

        var missingFields = new List<string>();
        var validationErrors = new List<string>();
        var normalizedName = string.IsNullOrWhiteSpace(customerName) ? null : customerName.Trim();
        var normalizedEmail = string.IsNullOrWhiteSpace(customerEmail) ? null : customerEmail.Trim();

        if (normalizedName is null)
        {
            missingFields.Add("customer name");
        }
        else if (normalizedName.Length > 150)
        {
            validationErrors.Add("Customer name must be 150 characters or fewer.");
        }

        if (normalizedEmail is null)
        {
            missingFields.Add("customer email");
        }
        else if (normalizedEmail.Length > 254 || !new EmailAddressAttribute().IsValid(normalizedEmail))
        {
            validationErrors.Add("Provide a valid customer email address.");
        }

        if (items.Count == 0)
        {
            missingFields.Add("at least one order item");
        }
        if (items.Count > MaximumDraftItems)
        {
            validationErrors.Add($"An order can contain at most {MaximumDraftItems} distinct input lines.");
        }

        var catalog = await _dbContext.ComputerParts
            .AsNoTracking()
            .Where(part => part.IsActive)
            .ToListAsync(cancellationToken);
        var requestedByPart = new Dictionary<int, (ComputerPart Part, long Quantity)>();
        foreach (var (input, index) in items.Take(MaximumDraftItems).Select((item, index) => (item, index)))
        {
            if (input is null)
            {
                validationErrors.Add($"Order item {index + 1} is empty.");
                continue;
            }

            if (input.Quantity is < 1 or > 1000)
            {
                validationErrors.Add($"Order item {index + 1} quantity must be between 1 and 1000.");
                continue;
            }

            var sku = string.IsNullOrWhiteSpace(input.Sku) ? null : input.Sku.Trim();
            if (sku is null && input.ComputerPartId is null)
            {
                missingFields.Add($"SKU or part ID for item {index + 1}");
                continue;
            }

            var partBySku = sku is null
                ? null
                : catalog.FirstOrDefault(part => string.Equals(part.Sku, sku, StringComparison.OrdinalIgnoreCase));
            var partById = input.ComputerPartId is int partId
                ? catalog.SingleOrDefault(part => part.Id == partId)
                : null;

            if (sku is not null && partBySku is null)
            {
                validationErrors.Add($"SKU {sku} was not found in the active catalog.");
            }
            if (input.ComputerPartId is not null && partById is null)
            {
                validationErrors.Add($"Part ID {input.ComputerPartId} was not found in the active catalog.");
            }
            if (partBySku is not null && partById is not null && partBySku.Id != partById.Id)
            {
                validationErrors.Add($"SKU {sku} and part ID {input.ComputerPartId} refer to different parts.");
                continue;
            }

            var part = partById ?? partBySku;
            if (part is null)
            {
                continue;
            }

            if (requestedByPart.TryGetValue(part.Id, out var existing))
            {
                requestedByPart[part.Id] = (part, existing.Quantity + input.Quantity);
            }
            else
            {
                requestedByPart.Add(part.Id, (part, input.Quantity));
            }
        }

        var draftItems = new List<PendingOrderDraftItem>();
        foreach (var (part, requestedQuantity) in requestedByPart.Values.OrderBy(entry => entry.Part.Id))
        {
            if (requestedQuantity > part.StockQty)
            {
                validationErrors.Add($"SKU {part.Sku} has only {part.StockQty} units available.");
            }
            if (requestedQuantity > int.MaxValue)
            {
                validationErrors.Add($"Requested quantity for SKU {part.Sku} is too large.");
                continue;
            }

            var quantity = (int)requestedQuantity;
            draftItems.Add(new PendingOrderDraftItem(
                part.Id,
                part.Sku,
                part.Name,
                quantity,
                part.UnitPrice,
                decimal.Round(part.UnitPrice * quantity, 2)));
        }

        var totalAmount = decimal.Round(draftItems.Sum(item => item.LineTotal), 2);
        var discountAmount = 0m;
        var vatAmount = decimal.Round((totalAmount - discountAmount) * VatRate, 2);
        var netAmount = decimal.Round(totalAmount - discountAmount + vatAmount, 2);
        var draft = new PendingOrderDraft(
            normalizedName,
            normalizedEmail,
            draftItems,
            totalAmount,
            discountAmount,
            vatAmount,
            netAmount,
            missingFields.Distinct(StringComparer.Ordinal).ToArray(),
            validationErrors.Distinct(StringComparer.Ordinal).ToArray(),
            DateTimeOffset.UtcNow);

        session.StateJson = SetPendingDraft(session.StateJson, draft).ToJsonString(JsonOptions);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToToolResult(draft);
    }

    [Description("Commit or cancel the pending draft identified by the current chat session key. Creation is allowed only when confirm is true, the draft is complete, the user explicitly approved its displayed total, and current stock and prices still match.")]
    public async Task<OrderDraftToolResult> ConfirmCreateOrderAsync(
        [Description("The current chat session key supplied by the application.")] string sessionKey,
        [Description("True only after explicit user confirmation. False cancels the draft without creating an order.")] bool confirm,
        CancellationToken cancellationToken)
    {
        var activeSessionKey = _sessionContext.RequireSessionKey();
        if (!Guid.TryParse(sessionKey, out var parsedSessionKey) || parsedSessionKey != activeSessionKey)
        {
            return EmptyResult("This order confirmation does not match the active chat session.");
        }

        if (!confirm)
        {
            return await CancelDraftAsync(activeSessionKey, cancellationToken);
        }

        var attempt = await TryCommitDraftAsync(activeSessionKey, cancellationToken);
        if (!attempt.InventoryConflict)
        {
            return attempt.Result;
        }

        return await RecordDraftErrorAsync(
            activeSessionKey,
            "Stock or catalog pricing changed while confirming. Review the catalog and prepare the draft again.",
            cancellationToken);
    }

    public async Task<OrderDraftToolResult?> GetPendingOrderDraftAsync(Guid sessionKey, CancellationToken cancellationToken)
    {
        var session = await _dbContext.ChatSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.SessionKey == sessionKey, cancellationToken);
        if (session is null)
        {
            return null;
        }

        var draft = GetPendingDraft(ReadStateBag(session.StateJson));
        return draft is null ? null : ToToolResult(draft);
    }

    private async Task<OrderDraftToolResult> CancelDraftAsync(Guid sessionKey, CancellationToken cancellationToken)
    {
        var session = await _dbContext.ChatSessions
            .SingleOrDefaultAsync(candidate => candidate.SessionKey == sessionKey, cancellationToken);
        if (session is null)
        {
            return EmptyResult("The active chat session was not found.");
        }

        var state = ReadStateBag(session.StateJson);
        var draft = GetPendingDraft(state);
        if (draft is null)
        {
            return EmptyResult("There is no pending order draft to cancel.");
        }

        state.Remove(PendingDraftKey);
        session.StateJson = state.ToJsonString(JsonOptions);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToToolResult(draft, canceled: true, message: "The pending order draft was canceled. No order was created.");
    }

    private async Task<(OrderDraftToolResult Result, bool InventoryConflict)> TryCommitDraftAsync(
        Guid sessionKey,
        CancellationToken cancellationToken)
    {
        await using var transaction = _dbContext.Database.CurrentTransaction is null
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var session = await _dbContext.ChatSessions
            .SingleOrDefaultAsync(candidate => candidate.SessionKey == sessionKey, cancellationToken);
        if (session is null)
        {
            return (EmptyResult("The active chat session was not found."), false);
        }

        var state = ReadStateBag(session.StateJson);
        var draft = GetPendingDraft(state);
        if (draft is null)
        {
            return (EmptyResult("There is no pending order draft. Prepare a complete draft before confirming."), false);
        }
        if (!draft.IsReadyForConfirmation)
        {
            return (ToToolResult(draft), false);
        }

        var partIds = draft.Items.Select(item => item.ComputerPartId).Distinct().ToArray();
        var currentParts = await _dbContext.ComputerParts
            .AsNoTracking()
            .Where(part => partIds.Contains(part.Id))
            .ToDictionaryAsync(part => part.Id, cancellationToken);
        var validationErrors = new List<string>();
        foreach (var item in draft.Items)
        {
            if (!currentParts.TryGetValue(item.ComputerPartId, out var part) || !part.IsActive)
            {
                validationErrors.Add($"Part {item.SkuSnapshot} is no longer active in the catalog.");
                continue;
            }
            if (part.Sku != item.SkuSnapshot || part.Name != item.ItemNameSnapshot || part.UnitPrice != item.UnitPriceSnapshot)
            {
                validationErrors.Add($"Catalog details or pricing for SKU {item.SkuSnapshot} changed. Prepare a fresh draft before confirming.");
            }
            if (part.StockQty < item.Quantity)
            {
                validationErrors.Add($"SKU {part.Sku} no longer has the requested quantity in stock.");
            }
        }

        if (validationErrors.Count > 0)
        {
            var updatedDraft = draft with
            {
                ValidationErrors = validationErrors.Distinct(StringComparer.Ordinal).ToArray()
            };
            session.StateJson = SetPendingDraft(session.StateJson, updatedDraft).ToJsonString(JsonOptions);
            await _dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return (ToToolResult(updatedDraft), false);
        }

        var currentDraftItems = draft.Items.Select(item =>
        {
            var part = currentParts[item.ComputerPartId];
            return new PendingOrderDraftItem(
                part.Id,
                part.Sku,
                part.Name,
                item.Quantity,
                part.UnitPrice,
                decimal.Round(part.UnitPrice * item.Quantity, 2));
        }).ToArray();
        var totalAmount = decimal.Round(currentDraftItems.Sum(item => item.LineTotal), 2);
        var discountAmount = 0m;
        var vatAmount = decimal.Round((totalAmount - discountAmount) * VatRate, 2);
        var netAmount = decimal.Round(totalAmount - discountAmount + vatAmount, 2);

        foreach (var item in currentDraftItems)
        {
            var updatedRows = await _dbContext.ComputerParts
                .Where(part => part.Id == item.ComputerPartId &&
                    part.IsActive &&
                    part.Sku == item.SkuSnapshot &&
                    part.UnitPrice == item.UnitPriceSnapshot &&
                    part.StockQty >= item.Quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(part => part.StockQty, part => part.StockQty - item.Quantity),
                    cancellationToken);
            if (updatedRows != 1)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }
                return (ToToolResult(draft), true);
            }
        }

        var now = DateTimeOffset.UtcNow;
        var order = new Order
        {
            OrderNo = $"PENDING-{Guid.NewGuid():N}",
            OrderDateUtc = now,
            CustomerName = draft.CustomerName!,
            CustomerEmail = draft.CustomerEmail!,
            Status = OrderStatus.New,
            TotalAmount = totalAmount,
            DiscountAmount = discountAmount,
            VatAmount = vatAmount,
            NetAmount = netAmount
        };
        foreach (var item in currentDraftItems)
        {
            order.Details.Add(new OrderDetail
            {
                ComputerPartId = item.ComputerPartId,
                ItemNameSnapshot = item.ItemNameSnapshot,
                SkuSnapshot = item.SkuSnapshot,
                Quantity = item.Quantity,
                UnitPriceSnapshot = item.UnitPriceSnapshot,
                LineTotal = item.LineTotal
            });
        }

        _dbContext.Orders.Add(order);
        state.Remove(PendingDraftKey);
        session.StateJson = state.ToJsonString(JsonOptions);
        await _dbContext.SaveChangesAsync(cancellationToken);
        order.OrderNo = await CreateOrderNumberAsync(order.Id, now.Year, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var completedDraft = draft with
        {
            Items = currentDraftItems,
            TotalAmount = totalAmount,
            DiscountAmount = discountAmount,
            VatAmount = vatAmount,
            NetAmount = netAmount
        };
        return (ToToolResult(
            completedDraft,
            created: true,
            orderNo: order.OrderNo,
            message: $"Order {order.OrderNo} was created after explicit confirmation."), false);
    }

    private async Task<OrderDraftToolResult> RecordDraftErrorAsync(
        Guid sessionKey,
        string error,
        CancellationToken cancellationToken)
    {
        var session = await _dbContext.ChatSessions
            .SingleOrDefaultAsync(candidate => candidate.SessionKey == sessionKey, cancellationToken);
        if (session is null)
        {
            return EmptyResult("The active chat session was not found.");
        }

        var state = ReadStateBag(session.StateJson);
        var draft = GetPendingDraft(state);
        if (draft is null)
        {
            return EmptyResult("The pending order draft is no longer available. No order was created.");
        }

        var updatedDraft = draft with
        {
            ValidationErrors = draft.ValidationErrors.Append(error).Distinct(StringComparer.Ordinal).ToArray()
        };
        session.StateJson = SetPendingDraft(session.StateJson, updatedDraft).ToJsonString(JsonOptions);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToToolResult(updatedDraft);
    }

    private async Task<ChatSession?> GetCurrentSessionAsync(CancellationToken cancellationToken)
    {
        var sessionId = _sessionContext.RequireSessionId();
        var sessionKey = _sessionContext.RequireSessionKey();
        return await _dbContext.ChatSessions.SingleOrDefaultAsync(
            session => session.Id == sessionId && session.SessionKey == sessionKey,
            cancellationToken);
    }

    private async Task<string> CreateOrderNumberAsync(int orderId, int year, CancellationToken cancellationToken)
    {
        var serial = (long)orderId;
        string orderNo;
        do
        {
            orderNo = $"ORD-{year}-{serial:D4}";
            serial++;
        }
        while (await _dbContext.Orders.AnyAsync(order => order.OrderNo == orderNo, cancellationToken));

        return orderNo;
    }

    private static JsonObject SetPendingDraft(string stateJson, PendingOrderDraft draft)
    {
        var state = ReadStateBag(stateJson);
        state[PendingDraftKey] = JsonSerializer.SerializeToNode(draft, JsonOptions);
        return state;
    }

    private static JsonObject ReadStateBag(string stateJson) =>
        JsonNode.Parse(stateJson) as JsonObject
        ?? throw new InvalidOperationException("Chat session state must be a JSON object.");

    private static PendingOrderDraft? GetPendingDraft(JsonObject state)
    {
        if (!state.TryGetPropertyValue(PendingDraftKey, out var pendingDraft))
        {
            return null;
        }

        return pendingDraft?.Deserialize<PendingOrderDraft>(JsonOptions)
            ?? throw new InvalidOperationException("The pending order draft in session state is invalid.");
    }

    private static OrderDraftToolResult ToToolResult(
        PendingOrderDraft draft,
        bool created = false,
        bool canceled = false,
        string? orderNo = null,
        string? message = null)
    {
        var statusMessage = message ?? (draft.IsReadyForConfirmation
            ? "Draft ready. Show the server-computed amounts and ask the customer for explicit confirmation before creating the order."
            : "Draft saved but incomplete. Ask for the missing fields or correct the validation errors before requesting confirmation.");

        return new OrderDraftToolResult(
            draft.IsReadyForConfirmation && !created && !canceled,
            created,
            canceled,
            statusMessage,
            orderNo,
            draft.CustomerName,
            draft.CustomerEmail,
            draft.Items.Select(item => new OrderDraftLineSummary(
                item.SkuSnapshot,
                item.ItemNameSnapshot,
                item.Quantity,
                item.UnitPriceSnapshot,
                item.LineTotal)).ToArray(),
            draft.TotalAmount,
            draft.DiscountAmount,
            draft.VatAmount,
            draft.NetAmount,
            draft.MissingFields,
            draft.ValidationErrors);
    }

    private static OrderDraftToolResult EmptyResult(string message) =>
        new(false, false, false, message, null, null, null, [], 0m, 0m, 0m, 0m, [], []);
}
