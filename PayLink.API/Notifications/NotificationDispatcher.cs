namespace PayLink.API.Notifications;

// Hard case 5: first attempt + 3 retries, then the message is marked undelivered.
public sealed class NotificationDispatcher(
    IEnumerable<INotificationSender> senders,
    TimeSpan retryDelay,
    ILogger<NotificationDispatcher> logger)
{
    private const int MaxAttempts = 4;

    public async Task<IReadOnlyList<DeliveryResult>> DispatchAsync(
        PaymentFinished payment, CancellationToken ct = default)
    {
        var message = payment.Outcome == PaymentOutcome.Completed
            ? $"Payment {payment.PaymentReference} completed."
            : $"Payment {payment.PaymentReference} failed. {payment.Reason}".TrimEnd();

        // Channels run in parallel so a broken SMS provider does not delay push.
        return await Task.WhenAll(senders.Select(s => SendAsync(s, payment, message, ct)));
    }

    private async Task<DeliveryResult> SendAsync(
        INotificationSender sender, PaymentFinished payment, string message, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await sender.SendAsync(payment.CustomerContact, message, ct);
                return new DeliveryResult(sender.Channel, DeliveryStatus.Delivered, attempt);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "{Channel} attempt {Attempt} failed for {Reference}",
                    sender.Channel, attempt, payment.PaymentReference);
                if (attempt < MaxAttempts)
                    await Task.Delay(retryDelay, ct);
            }
        }

        logger.LogError("{Channel} undelivered for {Reference}", sender.Channel, payment.PaymentReference);
        return new DeliveryResult(sender.Channel, DeliveryStatus.Undelivered, MaxAttempts);
    }
}
