using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Tests;

public sealed class OrderRepositoryTests
{
    [Theory]
    [InlineData(OrderStatus.New, OrderStatus.Processing, true)]
    [InlineData(OrderStatus.Processing, OrderStatus.Delivering, true)]
    [InlineData(OrderStatus.Delivering, OrderStatus.Complete, true)]
    [InlineData(OrderStatus.New, OrderStatus.Delivering, false)]
    [InlineData(OrderStatus.Complete, OrderStatus.New, false)]
    public void CanTransition_ValidatesAllowedTransitions(OrderStatus current, OrderStatus next, bool expected)
    {
        Assert.Equal(expected, OrderRepository.CanTransition(current, next));
    }

    [Fact]
    public void BuildStatusSummary_CountsEveryStatus()
    {
        Order[] orders =
        [
            new() { Status = OrderStatus.New },
            new() { Status = OrderStatus.New },
            new() { Status = OrderStatus.Processing },
            new() { Status = OrderStatus.Complete }
        ];

        var result = OrderRepository.BuildStatusSummary(orders);

        Assert.Equal(2, result[OrderStatus.New]);
        Assert.Equal(1, result[OrderStatus.Processing]);
        Assert.Equal(0, result[OrderStatus.Delivering]);
        Assert.Equal(1, result[OrderStatus.Complete]);
    }

    [Fact]
    public void BuildStatusSummary_ReturnsZeroForNoOrders()
    {
        var result = OrderRepository.BuildStatusSummary(Array.Empty<Order>());

        Assert.All(result.Values, count => Assert.Equal(0, count));
    }

    [Fact]
    public void SeedCatalogContains50DistinctActiveParts()
    {
        var parts = DatabaseSeeder.CreateComputerParts();

        Assert.Equal(50, parts.Count);
        Assert.Equal(50, parts.Select(part => part.Sku).Distinct().Count());
        Assert.All(parts, part =>
        {
            Assert.True(part.IsActive);
            Assert.True(part.UnitPrice > 0m);
            Assert.True(part.StockQty >= 0);
        });
    }

    [Fact]
    public void SeedOrdersContains200OrdersWithServerCalculatedTotals()
    {
        var orders = DatabaseSeeder.CreateOrders();

        Assert.Equal(200, orders.Count);
        Assert.Equal(200, orders.Select(order => order.Order.OrderNo).Distinct().Count());
        Assert.All(orders, seeded =>
        {
            var (order, details) = seeded;
            var total = decimal.Round(details.Sum(detail => detail.LineTotal), 2);
            Assert.Equal(total, order.TotalAmount);
            Assert.Equal(decimal.Round(total - order.DiscountAmount + order.VatAmount, 2), order.NetAmount);
            Assert.All(details, detail =>
                Assert.Equal(decimal.Round(detail.Quantity * detail.UnitPriceSnapshot, 2), detail.LineTotal));
        });
    }

    [Fact]
    public void SeedOrdersIncludeAllStatuses()
    {
        var statuses = DatabaseSeeder.CreateOrders()
            .Select(seed => seed.Order.Status)
            .Distinct()
            .ToHashSet();

        Assert.Equal(Enum.GetValues<OrderStatus>().ToHashSet(), statuses);
    }
}
