namespace StockFlow.Api.Entities;

public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Price { get; set; }

    /// <summary>When Quantity drops to or below this value, a LowStockThresholdReached event fires.</summary>
    public int LowStockThreshold { get; set; } = 5;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<StockMovement> Movements { get; set; } = [];
}
