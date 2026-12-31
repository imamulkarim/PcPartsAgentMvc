namespace PcPartsAgentMvc.Web.AI.Tools;

public sealed record OrderStatusToolResult(
    bool Found,
    string Message,
    string? OrderNo,
    string? Status,
    DateTimeOffset? OrderDateUtc,
    string? CustomerName,
    int? LineItemCount,
    decimal? NetAmount);

public sealed record CancellationEligibilityToolResult(
    bool Found,
    bool Eligible,
    string Message,
    string? OrderNo,
    string? Status,
    DateTimeOffset? OrderDateUtc,
    double? OrderAgeMinutes,
    string PolicyNote,
    string? PolicySummary = null,
    string? Citation = null);

public sealed record OrderDraftLineSummary(
    string Sku,
    string Name,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record OrderDraftToolResult(
    bool ReadyForConfirmation,
    bool Created,
    bool Canceled,
    string Message,
    string? OrderNo,
    string? CustomerName,
    string? CustomerEmail,
    IReadOnlyList<OrderDraftLineSummary> Items,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal VatAmount,
    decimal NetAmount,
    IReadOnlyList<string> MissingFields,
    IReadOnlyList<string> ValidationErrors);
