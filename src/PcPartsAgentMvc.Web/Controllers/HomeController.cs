using Microsoft.AspNetCore.Mvc;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;
using PcPartsAgentMvc.Web.Models;

namespace PcPartsAgentMvc.Web.Controllers;

public sealed class HomeController(OrderRepository orders) : Controller
{
    private readonly OrderRepository _orders = orders;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var counts = await _orders.GetStatusSummaryAsync(cancellationToken);
        var model = new HomeSummaryVm(
            counts[OrderStatus.New],
            counts[OrderStatus.Processing],
            counts[OrderStatus.Delivering],
            counts[OrderStatus.Complete]);

        return View(model);
    }
}
