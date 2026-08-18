namespace StockFlow.Shared.Events;

/// <summary>
/// Published every time a stock movement is recorded, regardless of direction.
/// Routing key: "stock.level.changed"
/// </summary>
public sealed record StockLevelChanged(
    Guid ProductId,
    string Sku,
    string ProductName,
    int PreviousQuantity,
    int NewQuantity,
    string MovementType, // "In" | "Out"
    int MovementQuantity,
    DateTimeOffset OccurredAt);

/// <summary>
/// Published (in addition to StockLevelChanged) when a movement drops a product's
/// quantity at or below its configured low-stock threshold.
/// Routing key: "stock.low-threshold"
/// </summary>
public sealed record LowStockThresholdReached(
    Guid ProductId,
    string Sku,
    string ProductName,
    int CurrentQuantity,
    int Threshold,
    DateTimeOffset OccurredAt);
