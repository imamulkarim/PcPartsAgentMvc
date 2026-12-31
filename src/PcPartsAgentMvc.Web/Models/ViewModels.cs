namespace PcPartsAgentMvc.Web.Models;

public sealed record HomeSummaryVm(int NewCount, int ProcessingCount, int DeliveringCount, int CompleteCount)
{
    public int TotalCount => NewCount + ProcessingCount + DeliveringCount + CompleteCount;
}

public sealed record ItemsIndexVm(IReadOnlyCollection<ComputerPartItemVm> Items);

public sealed record ComputerPartItemVm(int Id, string Sku, string Name, decimal UnitPrice, int StockQty, bool IsActive);

public sealed record OrdersIndexVm(IReadOnlyCollection<OrderSummaryVm> Orders);

public sealed record OrderSummaryVm(int Id, string OrderNo, DateTimeOffset OrderDateUtc, string CustomerName, Domain.OrderStatus Status, decimal NetAmount);

public sealed record OrderDetailsVm(
    int Id,
    string OrderNo,
    DateTimeOffset OrderDateUtc,
    string CustomerName,
    string CustomerEmail,
    Domain.OrderStatus Status,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal VatAmount,
    decimal NetAmount,
    IReadOnlyCollection<OrderDetailVm> Details);

public sealed record OrderDetailVm(string ItemNameSnapshot, string SkuSnapshot, int Quantity, decimal UnitPriceSnapshot, decimal LineTotal);
