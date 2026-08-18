using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using StockFlow.Shared.Events;
using StockFlow.Shared.Messaging;
using StockFlow.Worker.Data;

namespace StockFlow.Worker;

/// <summary>
/// Real RabbitMQ consumer: binds to the "stockflow.low-stock-alerts" queue (bound to the
/// stock-events topic exchange with routing key "stock.low-threshold") and, for every
/// LowStockThresholdReached event, writes a row into the notifications table. This is the
/// visible proof that pub/sub actually works end-to-end, not just that the API publishes.
/// </summary>
public sealed class LowStockAlertConsumer(
    IOptions<RabbitMqOptions> rabbitOptions,
    IDbContextFactory<NotificationsDbContext> dbContextFactory,
    ILogger<LowStockAlertConsumer> logger) : BackgroundService
{
    private IConnection? _connection;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = rabbitOptions.Value;
        var factory = new ConnectionFactory
        {
            HostName = opts.HostName,
            Port = opts.Port,
            UserName = opts.UserName,
            Password = opts.Password,
            VirtualHost = opts.VirtualHost
        };

        // The broker may still be starting; retry a few times before giving up.
        for (var attempt = 1; attempt <= 10 && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                _connection = await factory.CreateConnectionAsync(stoppingToken);
                break;
            }
            catch (Exception ex) when (attempt < 10)
            {
                logger.LogWarning(ex, "RabbitMQ not ready yet (attempt {Attempt}/10), retrying in 3s...", attempt);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }

        if (_connection is null)
        {
            logger.LogError("Could not connect to RabbitMQ after 10 attempts. Worker exiting.");
            return;
        }

        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.ExchangeDeclareAsync(
            RabbitMqOptions.StockExchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);
        await _channel.QueueDeclareAsync(
            RabbitMqOptions.LowStockQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        await _channel.QueueBindAsync(
            RabbitMqOptions.LowStockQueue, RabbitMqOptions.StockExchange,
            RabbitMqOptions.RoutingKeyLowThreshold, cancellationToken: stoppingToken);

        await _channel.BasicQosAsync(0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.Span);
                var evt = JsonSerializer.Deserialize<LowStockThresholdReached>(json)
                    ?? throw new JsonException("Payload deserialized to null.");

                await using var db = await dbContextFactory.CreateDbContextAsync(stoppingToken);
                db.Notifications.Add(new Notification
                {
                    ProductId = evt.ProductId,
                    Sku = evt.Sku,
                    Message = $"Low stock alert: '{evt.ProductName}' ({evt.Sku}) is at {evt.CurrentQuantity} units, " +
                              $"at or below its threshold of {evt.Threshold}.",
                    CreatedAt = evt.OccurredAt
                });
                await db.SaveChangesAsync(stoppingToken);

                logger.LogWarning(
                    "LOW STOCK ALERT: {ProductName} ({Sku}) at {Quantity}/{Threshold} — notification recorded.",
                    evt.ProductName, evt.Sku, evt.CurrentQuantity, evt.Threshold);

                await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process low-stock event; requeueing.");
                await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await _channel.BasicConsumeAsync(
            RabbitMqOptions.LowStockQueue, autoAck: false, consumer, cancellationToken: stoppingToken);

        logger.LogInformation("StockFlow.Worker is consuming from '{Queue}'.", RabbitMqOptions.LowStockQueue);

        await Task.Delay(Timeout.Infinite, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null) await _channel.CloseAsync(cancellationToken);
        if (_connection is not null) await _connection.CloseAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}
