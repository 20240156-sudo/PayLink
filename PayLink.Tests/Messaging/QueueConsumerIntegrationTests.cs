
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PayLink.API.Messaging;
using RabbitMQ.Client;
using Xunit;

namespace PayLink.Tests.Messaging;

public class QueueConsumerIntegrationTests
{
    public sealed record TestMessage(string Id);

    private static RabbitMqConnection CreateConnection()
    {
        var password = Environment.GetEnvironmentVariable(
            "PAYLINK_TEST_RABBITMQ_PASSWORD");

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Set PAYLINK_TEST_RABBITMQ_PASSWORD before running integration tests.");
        }

        var options = Options.Create(new RabbitMqOptions
        {
            Host = "localhost",
            Port = 5672,
            User = "paylink",
            Password = password
        });

        return new RabbitMqConnection(options);
    }

    private sealed class ProbeConsumer(
        RabbitMqConnection connection,
        string queue,
        bool shouldFail)
        : QueueConsumer<TestMessage>(
            connection,
            queue,
            NullLogger<ProbeConsumer>.Instance)
    {
        private int _attempts;

        public int Attempts => Volatile.Read(ref _attempts);

        protected override Task HandleAsync(
            TestMessage message,
            CancellationToken ct)
        {
            Interlocked.Increment(ref _attempts);

            if (shouldFail)
                throw new InvalidOperationException("Intentional test failure.");

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Successful_message_is_acknowledged()
    {
        await using var connection = CreateConnection();

        var queue = $"it.queueconsumer.success.{Guid.NewGuid():N}";
        var bus = new RabbitMqBus(connection);

        await bus.PublishAsync(queue, new TestMessage("success"));

        var consumer = new ProbeConsumer(connection, queue, false);

        try
        {
            await consumer.StartAsync(CancellationToken.None);

            await WaitUntilAsync(
                () => consumer.Attempts >= 1,
                TimeSpan.FromSeconds(10));

            await Task.Delay(500);

            Assert.Equal(1, consumer.Attempts);
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
            consumer.Dispose();
            await DeleteQueuesAsync(connection, queue);
        }
    }

    [Fact]
    public async Task Failed_message_is_retried_and_dead_lettered()
    {
        await using var connection = CreateConnection();

        var queue = $"it.queueconsumer.retry.{Guid.NewGuid():N}";
        var bus = new RabbitMqBus(connection);

        await bus.PublishAsync(queue, new TestMessage("retry"));

        var consumer = new ProbeConsumer(connection, queue, true);

        try
        {
            await consumer.StartAsync(CancellationToken.None);

            await WaitUntilAsync(
                () => consumer.Attempts >= 4,
                TimeSpan.FromSeconds(35));

            Assert.Equal(4, consumer.Attempts);

            var rabbit = await connection.GetConnectionAsync();
            await using var channel = await rabbit.CreateChannelAsync();

            BasicGetResult? deadLetter = null;
            var timer = Stopwatch.StartNew();

            while (timer.Elapsed < TimeSpan.FromSeconds(10))
            {
                deadLetter = await channel.BasicGetAsync(
                    queue + ".dead",
                    autoAck: true);

                if (deadLetter is not null)
                    break;

                await Task.Delay(100);
            }

            Assert.NotNull(deadLetter);
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
            consumer.Dispose();
            await DeleteQueuesAsync(connection, queue);
        }
    }

    private static async Task WaitUntilAsync(
        Func<bool> condition,
        TimeSpan timeout)
    {
        var timer = Stopwatch.StartNew();

        while (timer.Elapsed < timeout)
        {
            if (condition())
                return;

            await Task.Delay(100);
        }

        Assert.True(condition(), "Timed out waiting for the expected condition.");
    }

    private static async Task DeleteQueuesAsync(
        RabbitMqConnection connection,
        string queue)
    {
        var rabbit = await connection.GetConnectionAsync();
        await using var channel = await rabbit.CreateChannelAsync();

        await channel.QueueDeleteAsync(queue);
        await channel.QueueDeleteAsync(queue + ".retry");
        await channel.QueueDeleteAsync(queue + ".dead");
    }
}
