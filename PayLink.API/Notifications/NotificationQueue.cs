using System.Threading.Channels;

namespace PayLink.API.Notifications;

// In-process queue: the payment returns at once, sending happens in the background.
// Not durable. Replace with RabbitMQ in the event-driven step.
public sealed class NotificationQueue : IPaymentObserver
{
    private readonly Channel<PaymentFinished> _channel = Channel.CreateUnbounded<PaymentFinished>();

    public Task OnPaymentFinishedAsync(PaymentFinished payment, CancellationToken ct = default)
        => _channel.Writer.WriteAsync(payment, ct).AsTask();

    public IAsyncEnumerable<PaymentFinished> ReadAllAsync(CancellationToken ct)
        => _channel.Reader.ReadAllAsync(ct);
}

public sealed class NotificationWorker(NotificationQueue queue, NotificationDispatcher dispatcher)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var payment in queue.ReadAllAsync(stoppingToken))
            await dispatcher.DispatchAsync(payment, stoppingToken);
    }
}
