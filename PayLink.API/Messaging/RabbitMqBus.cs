
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PayLink.API.Messaging;

public static class Queues
{
    public const string PaymentFinished = "payment.finished";
    public const string SettlementReceived = "reconciliation.settlement";

    public static async Task DeclareAsync(
        IChannel channel,
        string queue,
        CancellationToken ct)
    {
        await channel.QueueDeclareAsync(
            queue + ".dead",
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: ct);

        // Keep the existing main queue declaration unchanged.
        await channel.QueueDeclareAsync(
            queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = queue + ".dead"
            },
            cancellationToken: ct);

        // Failed messages wait here before returning to the main queue.
        await channel.QueueDeclareAsync(
            queue + ".retry",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = 5000,
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = queue
            },
            cancellationToken: ct);
    }
}

public sealed class RabbitMqBus(RabbitMqConnection connection)
{
    public async Task PublishAsync<T>(
        string queue,
        T message,
        CancellationToken ct = default)
    {
        var rabbit = await connection.GetConnectionAsync(ct);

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
public abstract class QueueConsumer<T>(
    RabbitMqConnection connection,
    string queue,
    ILogger logger) : BackgroundService
{
    private const int MaxRetries = 3;

    protected abstract Task HandleAsync(T message, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var rabbit = await connection.GetConnectionAsync(stoppingToken);

                await using var channel = await rabbit.CreateChannelAsync(
                    new CreateChannelOptions(
                        publisherConfirmationsEnabled: true,
                        publisherConfirmationTrackingEnabled: true),
                    stoppingToken);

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

                        await channel.BasicAckAsync(
                            delivery.DeliveryTag,
                            false,
                            stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        var retryCount = GetRetryCount(delivery.BasicProperties);

                        if (retryCount < MaxRetries)
                        {
                            try
                            {
                                var headers = new Dictionary<string, object?>();

                                if (delivery.BasicProperties.Headers is not null)
                                {
                                    foreach (var header in delivery.BasicProperties.Headers)
                                    {
                                        headers[header.Key] = header.Value;
                                    }
                                }

                                headers["x-retry-count"] = retryCount + 1;

                                await channel.BasicPublishAsync(
                                    exchange: "",
                                    routingKey: queue + ".retry",
                                    mandatory: true,
                                    basicProperties: new BasicProperties
                                    {
                                        Persistent = true,
                                        Headers = headers
                                    },
                                    body: delivery.Body,
                                    cancellationToken: stoppingToken);

                                await channel.BasicAckAsync(
                                    delivery.DeliveryTag,
                                    false,
                                    stoppingToken);

                                logger.LogWarning(
                                    ex,
                                    "Message from {Queue} scheduled for retry {Retry}/{MaxRetries}",
                                    queue,
                                    retryCount + 1,
                                    MaxRetries);
                            }
                            catch (Exception publishException)
                                when (!stoppingToken.IsCancellationRequested)
                            {
                                logger.LogError(
                                    publishException,
                                    "Could not publish retry for {Queue}; requeuing original message",
                                    queue);

                                await channel.BasicNackAsync(
                                    delivery.DeliveryTag,
                                    false,
                                    true,
                                    stoppingToken);
                            }
                        }
                        else
                        {
                            logger.LogError(
                                ex,
                                "Message from {Queue} exhausted {MaxRetries} retries and will be dead-lettered",
                                queue,
                                MaxRetries);

                            await channel.BasicNackAsync(
                                delivery.DeliveryTag,
                                false,
                                false,
                                stoppingToken);
                        }
                    }
                };

                await channel.BasicConsumeAsync(
                    queue,
                    autoAck: false,
                    consumer,
                    stoppingToken);

                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    ex,
                    "Consumer of {Queue} not connected, retrying",
                    queue);

                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private static int GetRetryCount(IReadOnlyBasicProperties properties)
    {
        if (properties.Headers is null ||
            !properties.Headers.TryGetValue("x-retry-count", out var value) ||
            value is null)
        {
            return 0;
        }

        return value switch
        {
            int count => count,
            long count => checked((int)count),
            byte count => count,
            _ => 0
        };
    }
}
