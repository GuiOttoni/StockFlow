namespace StockFlow.Shared.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    /// <summary>Topic exchange all stock events are published to.</summary>
    public const string StockExchange = "stockflow.stock-events";

    /// <summary>Queue the notifications worker consumes from, bound to the low-stock routing key.</summary>
    public const string LowStockQueue = "stockflow.low-stock-alerts";

    public const string RoutingKeyLevelChanged = "stock.level.changed";
    public const string RoutingKeyLowThreshold = "stock.low-threshold";
}
