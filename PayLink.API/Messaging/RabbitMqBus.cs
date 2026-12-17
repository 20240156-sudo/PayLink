using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PayLink.API.Messaging;

public static class Queues
{
    public const string PaymentFinished = "payment.finished";
    public const string SettlementReceived = "reconciliation.settlement";

    // Messages that cannot be processed are moved to "<queue>.dead".
    public static async Task DeclareAsync(IChannel channel, string queue, CancellationToken ct)
    {
        await channel.QueueDeclareAsync(queue + ".dead", durable: true, exclusive: false,
            autoDelete: false, cancellationToken: ct);
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = queue + ".dead"
            },
            cancellationToken: ct);
    }
}

public sealed class RabbitMqBus(RabbitMqConnection connection)
{
    public async Task PublishAsync<T>(string queue, T message, CancellationToken ct = default)
    {
        var rabbit = await connection.GetConnectionAsync(ct);

        // With confirmations on, publish completes only after the broker accepts the message.
        await using var channel = await rabbit.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            ct);

        await Queues.DeclareAsync(channel, queue, ct);
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: queue,
            mandatory: true,
            basicProperties: new BasicProperties { Persistent = true },
            body: JsonSerializer.SerializeToUtf8Bytes(message),
            cancellationToken: ct);
    }
}

// Delivery is at least once: a handler can see the same message again after a crash.
public abstract class QueueConsumer<T>(RabbitMqConnection connection, string queue, ILogger logger)
    : BackgroundService
{
    protected abstract Task HandleAsync(T message, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var rabbit = await connection.GetConnectionAsync(stoppingToken);
                await using var channel = await rabbit.CreateChannelAsync(cancellationToken: stoppingToken);
                await Queues.DeclareAsync(channel, queue, stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        var message = JsonSerializer.Deserialize<T>(delivery.Body.Span)
                            ?? throw new JsonException("Empty message.");
                        await HandleAsync(message, stoppingToken);
                        await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "Message from {Queue} moved to dead-letter queue", queue);
                        await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(queue, autoAck: false, consumer, stoppingToken);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Consumer of {Queue} not connected, retrying", queue);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
