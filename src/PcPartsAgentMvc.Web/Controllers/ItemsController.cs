using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Models;

namespace PcPartsAgentMvc.Web.Controllers;

public sealed class ItemsController(AppDbContext dbContext) : Controller
{
    private readonly AppDbContext _dbContext = dbContext;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var items = await _dbContext.ComputerParts.AsNoTracking()
            .Where(part => part.IsActive)
            .OrderBy(part => part.Name)
            .Select(part => new ComputerPartItemVm(part.Id, part.Sku, part.Name, part.UnitPrice, part.StockQty, part.IsActive))
            .ToListAsync(cancellationToken);

        return View(new ItemsIndexVm(items));
    }
}
