using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace PcPartsAgentMvc.Web.Domain;

public sealed record OrderDraftItemInput(
    [property: Description("Catalog SKU when known; otherwise provide ComputerPartId.")] string? Sku = null,
    [property: Description("Catalog part ID when known; otherwise provide Sku.")] int? ComputerPartId = null,
    [property: Range(1, 1000), Description("Positive quantity requested for this part.")] int Quantity = 1);

public sealed record PendingOrderDraft(
    string? CustomerName,
    string? CustomerEmail,
    IReadOnlyList<PendingOrderDraftItem> Items,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal VatAmount,
    decimal NetAmount,
    IReadOnlyList<string> MissingFields,
    IReadOnlyList<string> ValidationErrors,
    DateTimeOffset PreparedAtUtc)
{
    public bool IsReadyForConfirmation =>
        Items.Count > 0 && MissingFields.Count == 0 && ValidationErrors.Count == 0;
}

public sealed record PendingOrderDraftItem(
    int ComputerPartId,
    string SkuSnapshot,
    string ItemNameSnapshot,
    int Quantity,
    decimal UnitPriceSnapshot,
    decimal LineTotal);
