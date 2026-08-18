using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using StockFlow.Shared.Events;
using StockFlow.Shared.Messaging;

namespace StockFlow.Api.Messaging;

public interface IStockEventPublisher
{
    Task PublishStockLevelChangedAsync(StockLevelChanged evt, CancellationToken ct = default);
    Task PublishLowStockThresholdReachedAsync(LowStockThresholdReached evt, CancellationToken ct = default);
}

/// <summary>
/// Owns a single long-lived RabbitMQ connection/channel for the API process and publishes
/// domain events to the "stockflow.stock-events" topic exchange. The exchange + queue +
/// bindings are declared here (idempotent) so the API can be first to start.
/// </summary>
public sealed class StockEventPublisher : IStockEventPublisher, IAsyncDisposable
{
    private readonly ILogger<StockEventPublisher> _logger;
    private readonly Task<IConnection> _connectionTask;
    private IChannel? _channel;
    private readonly SemaphoreSlim _initLock = new(1, 1);

    public StockEventPublisher(IOptions<RabbitMqOptions> options, ILogger<StockEventPublisher> logger)
    {
        _logger = logger;
        var opts = options.Value;
        var factory = new ConnectionFactory
        {
            HostName = opts.HostName,
            Port = opts.Port,
            UserName = opts.UserName,
            Password = opts.Password,
            VirtualHost = opts.VirtualHost
        };
        _connectionTask = factory.CreateConnectionAsync();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await _initLock.WaitAsync(ct);
        try
        {
            if (_channel is { IsOpen: true })
            {
                return _channel;
            }

            var connection = await _connectionTask;
            _channel = await connection.CreateChannelAsync(cancellationToken: ct);

            await _channel.ExchangeDeclareAsync(
                RabbitMqOptions.StockExchange, ExchangeType.Topic, durable: true, cancellationToken: ct);

            await _channel.QueueDeclareAsync(
                RabbitMqOptions.LowStockQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);

            await _channel.QueueBindAsync(
                RabbitMqOptions.LowStockQueue, RabbitMqOptions.StockExchange,
                RabbitMqOptions.RoutingKeyLowThreshold, cancellationToken: ct);

            return _channel;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public Task PublishStockLevelChangedAsync(StockLevelChanged evt, CancellationToken ct = default) =>
        PublishAsync(RabbitMqOptions.RoutingKeyLevelChanged, evt, ct);

    public Task PublishLowStockThresholdReachedAsync(LowStockThresholdReached evt, CancellationToken ct = default) =>
        PublishAsync(RabbitMqOptions.RoutingKeyLowThreshold, evt, ct);

    private async Task PublishAsync<T>(string routingKey, T payload, CancellationToken ct)
    {
        var channel = await GetChannelAsync(ct);
        var body = JsonSerializer.SerializeToUtf8Bytes(payload);
        var props = new BasicProperties { ContentType = "application/json", DeliveryMode = DeliveryModes.Persistent };

        await channel.BasicPublishAsync(
            RabbitMqOptions.StockExchange, routingKey, mandatory: false, props, body, ct);

        _logger.LogInformation("Published {RoutingKey} ({Bytes} bytes)", routingKey, body.Length);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync();
        }
        if (_connectionTask.IsCompletedSuccessfully)
        {
            await _connectionTask.Result.CloseAsync();
        }
    }
}
