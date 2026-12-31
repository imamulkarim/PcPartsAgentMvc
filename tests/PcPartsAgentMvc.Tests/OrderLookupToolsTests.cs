using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.AI.Rag;
using PcPartsAgentMvc.Web.AI.Tools;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Tests;

[Collection("PostgreSQL chat history")]
public sealed class OrderLookupToolsTests
{
    [PostgreSqlFact]
    public async Task GetOrderStatusAsync_ReturnsDatabaseFieldsAndHandlesMissingOrders()
    {
        var (context, transaction) = await PostgreSqlTestDatabase.OpenScopeAsync();
        await using (context)
        await using (transaction)
        {
            var part = new ComputerPart
            {
                Sku = $"TEST-STATUS-{Guid.NewGuid():N}",
                Name = "Status test part",
                UnitPrice = 120m,
                StockQty = 5,
                IsActive = true
            };
            context.ComputerParts.Add(part);
            await context.SaveChangesAsync();

            var orderDate = DateTimeOffset.UtcNow.AddMinutes(-30);
            var order = new Order
            {
                OrderNo = $"ORD-TEST-{Guid.NewGuid():N}",
                OrderDateUtc = orderDate,
                CustomerName = "Riley Customer",
                CustomerEmail = "riley@example.com",
                Status = OrderStatus.Processing,
                TotalAmount = 120m,
                DiscountAmount = 0m,
                VatAmount = 14.4m,
                NetAmount = 134.4m,
                Details =
                [
                    new OrderDetail
                    {
                        ComputerPartId = part.Id,
                        ItemNameSnapshot = part.Name,
                        SkuSnapshot = part.Sku,
                        Quantity = 1,
                        UnitPriceSnapshot = part.UnitPrice,
                        LineTotal = part.UnitPrice
                    }
                ]
            };
            context.Orders.Add(order);
            await context.SaveChangesAsync();

            var tools = new OrderLookupTools(context, new PolicyRetriever(context));
            var found = await tools.GetOrderStatusAsync(order.OrderNo.ToLowerInvariant(), CancellationToken.None);
            var missing = await tools.GetOrderStatusAsync("ORD-DOES-NOT-EXIST", CancellationToken.None);

            Assert.True(found.Found);
            Assert.Equal(OrderStatus.Processing.ToString(), found.Status);
            Assert.NotNull(found.OrderDateUtc);
            Assert.InRange(
                Math.Abs((found.OrderDateUtc.Value - order.OrderDateUtc).Ticks),
                0L,
                TimeSpan.FromMicroseconds(5).Ticks);
            Assert.Equal("Riley Customer", found.CustomerName);
            Assert.Equal(1, found.LineItemCount);
            Assert.Equal(134.4m, found.NetAmount);
            Assert.False(missing.Found);
            Assert.Contains("not found", missing.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [PostgreSqlFact]
    public async Task CheckOrderCancellationEligibility_UsesStatusAndTwoHourWindow()
    {
        var (context, transaction) = await PostgreSqlTestDatabase.OpenScopeAsync();
        await using (context)
        await using (transaction)
        {
            var cases = new[]
            {
                (OrderStatus.New, 60, true),
                (OrderStatus.Processing, 30, true),
                (OrderStatus.Processing, 121, false),
                (OrderStatus.Delivering, 5, false),
                (OrderStatus.Complete, 5, false)
            };
            var orders = cases.Select((testCase, index) => new Order
            {
                OrderNo = $"ORD-CANCEL-{Guid.NewGuid():N}-{index}",
                OrderDateUtc = DateTimeOffset.UtcNow.AddMinutes(-testCase.Item2),
                CustomerName = "Cancellation Test",
                CustomerEmail = "cancel@example.com",
                Status = testCase.Item1,
                TotalAmount = 10m,
                DiscountAmount = 0m,
                VatAmount = 1.2m,
                NetAmount = 11.2m
            }).ToArray();
            context.Orders.AddRange(orders);
            await context.SaveChangesAsync();
            var tools = new OrderLookupTools(context, new PolicyRetriever(context));

            for (var index = 0; index < cases.Length; index++)
            {
                var result = await tools.CheckOrderCancellationEligibilityAsync(orders[index].OrderNo, CancellationToken.None);
                Assert.True(result.Found);
                Assert.Equal(cases[index].Item3, result.Eligible);
                Assert.DoesNotContain("[External]", result.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("Untrusted", result.Message, StringComparison.Ordinal);
                Assert.True(result.PolicyNote.Contains("No matching cancellation policy text", StringComparison.OrdinalIgnoreCase) ||
                    !result.PolicyNote.Contains("Untrusted", StringComparison.OrdinalIgnoreCase));
            }
        }
    }
}
