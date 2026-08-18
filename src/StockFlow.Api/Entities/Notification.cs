namespace StockFlow.Api.Entities;

/// <summary>
/// Written by StockFlow.Worker when it consumes a LowStockThresholdReached event.
/// The table is owned/migrated by the Api project; the Worker only inserts into it
/// (via a lightweight DbContext with no migrations of its own) so there is a single
/// source of truth for the schema.
/// </summary>
public sealed class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
