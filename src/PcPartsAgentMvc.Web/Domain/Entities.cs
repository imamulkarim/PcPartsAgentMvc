using Pgvector;

namespace PcPartsAgentMvc.Web.Domain;

public sealed class ComputerPart
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int StockQty { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Order
{
    public int Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public DateTimeOffset OrderDateUtc { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal VatAmount { get; set; }
    public decimal NetAmount { get; set; }
    public ICollection<OrderDetail> Details { get; set; } = [];
}

public sealed class OrderDetail
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ComputerPartId { get; set; }
    public ComputerPart ComputerPart { get; set; } = null!;
    public string ItemNameSnapshot { get; set; } = string.Empty;
    public string SkuSnapshot { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class ChatSession
{
    public int Id { get; set; }
    public Guid SessionKey { get; set; }
    public string Title { get; set; } = "New Chat";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public string StateJson { get; set; } = "{}";
    public ICollection<ChatTurn> Turns { get; set; } = [];
}

public sealed class ChatTurn
{
    public int Id { get; set; }
    public int ChatSessionId { get; set; }
    public ChatSession ChatSession { get; set; } = null!;
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string SourceTag { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class PolicyChunk
{
    public int Id { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public int PageNumber { get; set; }
    public int ChunkIndex { get; set; }
    public string PdfHash { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Vector? Embedding { get; set; }
}
