using Microsoft.AspNetCore.Mvc;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;
using PcPartsAgentMvc.Web.Models;

namespace PcPartsAgentMvc.Web.Controllers;

public sealed class OrdersController(OrderRepository orders) : Controller
{
    private readonly OrderRepository _orders = orders;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var orders = await _orders.GetOrdersAsync(cancellationToken);
        var model = new OrdersIndexVm(orders.Select(order => new OrderSummaryVm(
            order.Id, order.OrderNo, order.OrderDateUtc, order.CustomerName, order.Status, order.NetAmount)).ToList());

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var order = await _orders.GetOrderDetailsAsync(id, cancellationToken);
        if (order is null)
        {
            return NotFound();
        }

        var model = new OrderDetailsVm(
            order.Id,
            order.OrderNo,
            order.OrderDateUtc,
            order.CustomerName,
            order.CustomerEmail,
            order.Status,
            order.TotalAmount,
            order.DiscountAmount,
            order.VatAmount,
            order.NetAmount,
            order.Details.Select(detail => new OrderDetailVm(
                detail.ItemNameSnapshot,
                detail.SkuSnapshot,
                detail.Quantity,
                detail.UnitPriceSnapshot,
                detail.LineTotal)).ToList());

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, OrderStatus status, CancellationToken cancellationToken)
    {
        if (!await _orders.TryUpdateStatusAsync(id, status, cancellationToken))
        {
            return BadRequest("The requested status transition is not allowed.");
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
