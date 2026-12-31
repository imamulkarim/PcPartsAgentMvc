using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;
using PcPartsAgentMvc.Web.AI.Rag;

namespace PcPartsAgentMvc.Web.AI.Tools;

public sealed class OrderLookupTools(AppDbContext dbContext, PolicyRetriever policyRetriever)
{
    private static readonly TimeSpan CancellationWindow = TimeSpan.FromHours(2);
    private readonly AppDbContext _dbContext = dbContext;
    private readonly PolicyRetriever _policyRetriever = policyRetriever;

    [Description("Look up an existing order and return its status, date, customer name, line item count, and server-stored net amount. Do not invent order data.")]
    public async Task<OrderStatusToolResult> GetOrderStatusAsync(
        [Description("The order number, for example ORD-2026-0001.")] string orderNo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNo);
        var normalizedOrderNo = orderNo.Trim().ToUpperInvariant();
        var order = await _dbContext.Orders
            .AsNoTracking()
            .Where(candidate => candidate.OrderNo.ToUpper() == normalizedOrderNo)
            .Select(candidate => new
            {
                candidate.OrderNo,
                candidate.Status,
                candidate.OrderDateUtc,
                candidate.CustomerName,
                candidate.NetAmount,
                LineItemCount = candidate.Details.Count
            })
            .SingleOrDefaultAsync(cancellationToken);

        return order is null
            ? new OrderStatusToolResult(false, $"Order {normalizedOrderNo} was not found.", normalizedOrderNo, null, null, null, null, null)
            : new OrderStatusToolResult(
                true,
                $"Order {order.OrderNo} is {order.Status}.",
                order.OrderNo,
                order.Status.ToString(),
                order.OrderDateUtc,
                order.CustomerName,
                order.LineItemCount,
                order.NetAmount);
    }

    [Description("Check cancellation eligibility using order status and age: New or Processing orders no older than two hours may be eligible; Delivering and Complete orders are ineligible. Include relevant cited External cancellation policy excerpts when available.")]
    public async Task<CancellationEligibilityToolResult> CheckOrderCancellationEligibilityAsync(
        [Description("The order number to check.")] string orderNo,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNo);
        var normalizedOrderNo = orderNo.Trim().ToUpperInvariant();
        var order = await _dbContext.Orders
            .AsNoTracking()
            .Where(candidate => candidate.OrderNo.ToUpper() == normalizedOrderNo)
            .Select(candidate => new { candidate.OrderNo, candidate.Status, candidate.OrderDateUtc })
            .SingleOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            var missingMatches = await _policyRetriever.SearchAsync("order cancellation cancellation policy", 3, cancellationToken);
            var missingPolicyNote = PolicyRetriever.FormatCitations(missingMatches, "No matching cancellation policy text was found.");
            return new CancellationEligibilityToolResult(
                false,
                false,
                $"No, Order {normalizedOrderNo} cannot be canceled because it was not found.",
                normalizedOrderNo,
                null,
                null,
                null,
                missingPolicyNote,
                "No matching cancellation policy text was found.",
                "Source: Terms & Conditions — Section 2: Order Cancellation Policy (page unavailable)");
        }

        var age = DateTimeOffset.UtcNow - order.OrderDateUtc;
        var statusAllowsCancellation = order.Status is OrderStatus.New or OrderStatus.Processing;
        var eligible = statusAllowsCancellation && age >= TimeSpan.Zero && age <= CancellationWindow;
        var message = eligible
            ? $"Yes, Order {order.OrderNo} is eligible for cancellation."
            : $"No, Order {order.OrderNo} cannot be canceled.";

        var policyMatches = await _policyRetriever.SearchAsync("order cancellation cancellation policy eligibility", 5, cancellationToken);
        var policyNote = PolicyRetriever.FormatCitations(policyMatches, "No matching cancellation policy text was found in the ingested PDF.");
        var policySummary = PolicyRetriever.GetCancellationPolicySummary(policyMatches);
        var citation = PolicyRetriever.GetCleanCitation(policyMatches);
        return new CancellationEligibilityToolResult(
            true,
            eligible,
            message,
            order.OrderNo,
            order.Status.ToString(),
            order.OrderDateUtc,
            Math.Round(age.TotalMinutes, 1, MidpointRounding.AwayFromZero),
            policyNote,
            policySummary,
            citation);
    }
}
