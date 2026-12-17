using PayLink.API.Messaging;

namespace PayLink.API.Notifications;

public sealed class RabbitMqPaymentObserver(RabbitMqBus bus) : IPaymentObserver
{
    public async Task OnPaymentFinishedAsync(PaymentFinished payment, CancellationToken ct = default)
    {
        // A broker outage must not hold the payment request for long.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        await bus.PublishAsync(Queues.PaymentFinished, payment, timeout.Token);
    }
}

public sealed class NotificationConsumer(
    RabbitMqConnection connection,
    NotificationDispatcher dispatcher,
    ILogger<NotificationConsumer> logger)
    : QueueConsumer<PaymentFinished>(connection, Queues.PaymentFinished, logger)
{
    protected override Task HandleAsync(PaymentFinished message, CancellationToken ct)
        => dispatcher.DispatchAsync(message, ct);
}
