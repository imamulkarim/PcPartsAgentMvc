using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Web.Data;

public sealed class OrderRepository(AppDbContext dbContext)
{
    private readonly AppDbContext _dbContext = dbContext;

    public async Task<IReadOnlyDictionary<OrderStatus, int>> GetStatusSummaryAsync(CancellationToken cancellationToken)
    {
        var counts = await _dbContext.Orders.AsNoTracking()
            .GroupBy(order => order.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return Enum.GetValues<OrderStatus>().ToDictionary(
            status => status,
            status => counts.FirstOrDefault(entry => entry.Status == status)?.Count ?? 0);
    }

    public async Task<IReadOnlyList<Order>> GetOrdersAsync(CancellationToken cancellationToken) =>
        await _dbContext.Orders.AsNoTracking().OrderBy(order => order.Id).ToListAsync(cancellationToken);

    public async Task<Order?> GetOrderDetailsAsync(int orderId, CancellationToken cancellationToken) =>
        await _dbContext.Orders.AsNoTracking().Include(order => order.Details).SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken);

    public static IReadOnlyDictionary<OrderStatus, int> BuildStatusSummary(IEnumerable<Order> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        var counts = orders.GroupBy(order => order.Status)
            .ToDictionary(group => group.Key, group => group.Count());

        return Enum.GetValues<OrderStatus>().ToDictionary(
            status => status,
            status => counts.GetValueOrDefault(status));
    }

    public static bool CanTransition(OrderStatus current, OrderStatus next) =>
        current switch
        {
            OrderStatus.New => next == OrderStatus.Processing,
            OrderStatus.Processing => next == OrderStatus.Delivering,
            OrderStatus.Delivering => next == OrderStatus.Complete,
            OrderStatus.Complete => false,
            _ => false
        };

    public async Task<bool> TryUpdateStatusAsync(int orderId, OrderStatus nextStatus, CancellationToken cancellationToken)
    {
        var order = await _dbContext.Orders.SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken);
        if (order is null || !CanTransition(order.Status, nextStatus))
        {
            return false;
        }

        order.Status = nextStatus;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
