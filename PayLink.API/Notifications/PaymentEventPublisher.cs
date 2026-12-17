
namespace PayLink.API.Notifications;

// Subject of the Observer pattern. A failing observer never fails the payment.
public sealed class PaymentEventPublisher(
    IEnumerable<IPaymentObserver> observers,
    ILogger<PaymentEventPublisher> logger)
    : IPaymentEventPublisher
{
    public async Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
    {
        foreach (var observer in observers)
        {
            try
            {
                await observer.OnPaymentFinishedAsync(payment, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Observer failed for payment {Reference}", payment.PaymentReference);
            }
        }
    }
}
