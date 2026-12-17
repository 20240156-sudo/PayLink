namespace PayLink.API.Notifications;

// Proposed contract: agree on it with Part A before merging.
public enum PaymentOutcome { Completed, Failed }

public sealed record PaymentFinished(
    string PaymentReference,
    string CustomerContact,
    PaymentOutcome Outcome,
    string? Reason = null);
public interface IPaymentEventPublisher
{
    Task PublishAsync(
        PaymentFinished payment,
        CancellationToken ct = default);
}
// Observer pattern: the payment module publishes, observers react.

public interface IPaymentObserver
{
    Task OnPaymentFinishedAsync(PaymentFinished payment, CancellationToken ct = default);
}

public interface INotificationSender
{
    string Channel { get; }
    Task SendAsync(string contact, string message, CancellationToken ct = default);
}

public enum DeliveryStatus { Delivered, Undelivered }

public sealed record DeliveryResult(string Channel, DeliveryStatus Status, int Attempts);
