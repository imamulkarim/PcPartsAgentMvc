using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Web.Data;

public sealed class DatabaseSeeder(AppDbContext dbContext, ILogger<DatabaseSeeder> logger)
{
    private readonly AppDbContext _dbContext = dbContext;
    private readonly ILogger<DatabaseSeeder> _logger = logger;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        await SeedComputerPartsAsync(cancellationToken);
        await SeedOrdersAsync(cancellationToken);
        _logger.LogInformation("Database seed verification completed.");
    }

    public static IReadOnlyList<ComputerPart> CreateComputerParts()
    {
        (string Name, string Category, decimal Price)[] catalog =
        [
            ("Ryzen 7 9800X3D", "CPU", 479.99m), ("Ryzen 9 9950X", "CPU", 649.99m),
            ("Core i7-14700K", "CPU", 419.99m), ("Core i9-14900K", "CPU", 589.99m),
            ("Ryzen 5 9600X", "CPU", 279.99m), ("Radeon RX 7900 XT", "GPU", 749.00m),
            ("Radeon RX 7800 XT", "GPU", 499.99m), ("GeForce RTX 4070 SUPER", "GPU", 599.99m),
            ("GeForce RTX 4080 SUPER", "GPU", 999.99m), ("GeForce RTX 4090", "GPU", 1599.99m),
            ("GeForce RTX 4060", "GPU", 299.99m), ("X870E Gaming WiFi", "Motherboard", 399.99m),
            ("B650E Strix", "Motherboard", 329.99m), ("Z790 AORUS Elite", "Motherboard", 279.99m),
            ("B760M Mortar", "Motherboard", 189.99m), ("X670E Aorus Pro", "Motherboard", 299.99m),
            ("32GB DDR5-6000 Kit", "Memory", 119.99m), ("64GB DDR5-6000 Kit", "Memory", 229.99m),
            ("32GB DDR5-5600 Kit", "Memory", 109.99m), ("16GB DDR5-5200 Kit", "Memory", 69.99m),
            ("Corsair Vengeance 64GB", "Memory", 219.99m), ("Samsung 990 Pro 2TB", "Storage", 169.99m),
            ("Samsung 990 EVO 1TB", "Storage", 99.99m), ("WD Black SN850X 2TB", "Storage", 179.99m),
            ("Crucial T500 2TB", "Storage", 149.99m), ("Seagate FireCuda 530 4TB", "Storage", 329.99m),
            ("Corsair RM1000x", "PSU", 189.99m), ("Seasonic Focus GX-850", "PSU", 149.99m),
            ("Cooler Master MWE 750", "PSU", 89.99m), ("be quiet! Pure Power 12 1000W", "PSU", 199.99m),
            ("NZXT H7 Flow", "Case", 139.99m), ("Fractal North", "Case", 149.99m),
            ("Corsair 4000D Airflow", "Case", 104.99m), ("Lian Li O11 Dynamic", "Case", 169.99m),
            ("Phanteks G500A", "Case", 129.99m), ("Arctic Liquid Freezer III 360", "Cooling", 119.99m),
            ("Noctua NH-D15", "Cooling", 109.99m), ("Corsair H150i Elite", "Cooling", 179.99m),
            ("Noctua NH-U12S Redux", "Cooling", 64.99m), ("DeepCool LT720", "Cooling", 129.99m),
            ("LG 27GP850", "Monitor", 349.99m), ("Dell Alienware AW3423DW", "Monitor", 999.99m),
            ("Samsung Odyssey G7", "Monitor", 699.99m), ("ASUS ProArt PA279CV", "Monitor", 449.99m),
            ("BenQ EX2710Q", "Monitor", 399.99m), ("Logitech G915 X", "Peripherals", 249.99m),
            ("Keychron V3 Max", "Peripherals", 119.99m), ("Logitech G Pro X Superlight", "Peripherals", 159.99m),
            ("SteelSeries Aerox 5", "Peripherals", 79.99m), ("ASUS ROG Gladius III", "Peripherals", 89.99m)
        ];

        return catalog.Select((item, index) => new ComputerPart
        {
            Id = index + 1,
            Sku = $"PART-{item.Category.ToUpperInvariant().Replace(" ", "-")}-{index + 1:D3}",
            Name = item.Name,
            UnitPrice = item.Price,
            StockQty = 5 + ((index * 7) % 46),
            IsActive = true
        }).ToList();
    }

    public static IReadOnlyList<(Order Order, IReadOnlyList<OrderDetail> Details)> CreateOrders()
    {
        var parts = CreateComputerParts();
        var customers = new[] { "Alex Morgan", "Jamie Lee", "Taylor Kim", "Jordan Patel", "Casey Chen", "Robin Shah" };
        var result = new List<(Order, IReadOnlyList<OrderDetail>)>(200);

        for (var i = 1; i <= 200; i++)
        {
            var status = (OrderStatus)((i - 1) % 4);
            var orderDate = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero).AddDays(i - 1).AddHours(i % 12);
            var lineCount = (i % 3) + 1;
            var details = new List<OrderDetail>(lineCount);

            for (var line = 0; line < lineCount; line++)
            {
                var part = parts[(i * 5 + line * 11) % parts.Count];
                var quantity = (i + line) % 3 == 0 ? 2 : 1;
                var unitPrice = part.UnitPrice;
                details.Add(new OrderDetail
                {
                    ComputerPartId = part.Id,
                    ComputerPart = part,
                    ItemNameSnapshot = part.Name,
                    SkuSnapshot = part.Sku,
                    Quantity = quantity,
                    UnitPriceSnapshot = unitPrice,
                    LineTotal = decimal.Round(quantity * unitPrice, 2)
                });
            }

            var total = decimal.Round(details.Sum(detail => detail.LineTotal), 2);
            var discount = i % 10 == 0 ? decimal.Round(total * 0.05m, 2) : 0m;
            var vat = decimal.Round((total - discount) * 0.12m, 2);
            var net = decimal.Round(total - discount + vat, 2);
            var customer = customers[(i - 1) % customers.Length];
            var order = new Order
            {
                Id = i,
                OrderNo = $"ORD-2026-{i:D4}",
                OrderDateUtc = orderDate,
                CustomerName = customer,
                CustomerEmail = $"{customer.Replace(" ", ".").ToLowerInvariant()}@example.com",
                Status = status,
                TotalAmount = total,
                DiscountAmount = discount,
                VatAmount = vat,
                NetAmount = net
            };

            result.Add((order, details));
        }

        return result;
    }

    private async Task SeedComputerPartsAsync(CancellationToken cancellationToken)
    {
        foreach (var seed in CreateComputerParts())
        {
            var existing = await _dbContext.ComputerParts.SingleOrDefaultAsync(part => part.Sku == seed.Sku, cancellationToken);
            if (existing is null)
            {
                _dbContext.ComputerParts.Add(new ComputerPart
                {
                    Sku = seed.Sku,
                    Name = seed.Name,
                    UnitPrice = seed.UnitPrice,
                    StockQty = seed.StockQty,
                    IsActive = true
                });
            }
            else
            {
                existing.Name = seed.Name;
                existing.UnitPrice = seed.UnitPrice;
                existing.StockQty = seed.StockQty;
                existing.IsActive = true;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedOrdersAsync(CancellationToken cancellationToken)
    {
        var existingOrderNumbers = await _dbContext.Orders
            .Select(order => order.OrderNo)
            .ToHashSetAsync(cancellationToken);
        var partsBySku = await _dbContext.ComputerParts
            .AsNoTracking()
            .ToDictionaryAsync(part => part.Sku, cancellationToken);

        foreach (var (seed, seedDetails) in CreateOrders())
        {
            if (existingOrderNumbers.Contains(seed.OrderNo))
            {
                continue;
            }

            var order = new Order
            {
                OrderNo = seed.OrderNo,
                OrderDateUtc = seed.OrderDateUtc,
                CustomerName = seed.CustomerName,
                CustomerEmail = seed.CustomerEmail,
                Status = seed.Status,
                TotalAmount = seed.TotalAmount,
                DiscountAmount = seed.DiscountAmount,
                VatAmount = seed.VatAmount,
                NetAmount = seed.NetAmount
            };

            foreach (var seedDetail in seedDetails)
            {
                var part = partsBySku[seedDetail.SkuSnapshot];
                order.Details.Add(new OrderDetail
                {
                    ComputerPartId = part.Id,
                    ItemNameSnapshot = seedDetail.ItemNameSnapshot,
                    SkuSnapshot = seedDetail.SkuSnapshot,
                    Quantity = seedDetail.Quantity,
                    UnitPriceSnapshot = seedDetail.UnitPriceSnapshot,
                    LineTotal = decimal.Round(seedDetail.Quantity * seedDetail.UnitPriceSnapshot, 2)
                });
            }

            _dbContext.Orders.Add(order);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
