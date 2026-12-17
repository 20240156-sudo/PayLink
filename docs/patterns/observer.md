# Observer: payment notifications

## Problem
When a payment completes or fails, the customer must get an SMS and a push message.
The payment module should not know who reacts, and an SMS outage must not fail the payment.

## Code before (illustrative: this version was never committed)
```csharp
public async Task FinishAsync(Payment payment)
{
    payment.Complete();
    await _sms.SendAsync(payment.Phone, "Payment completed."); // an SMS outage fails the flow
    await _push.SendAsync(payment.Phone, "Payment completed.");
}
```

## AI refactoring prompt and answer
TODO: paste the real prompt you send, the tool name and its answer.

## Critique
- The publisher catches observer errors, so a broker outage loses the notification. An outbox is needed.
- Delivery is at least once, so a customer can receive the same message twice.
- "Undelivered" is only logged, not stored.
- The consumer handles one message at a time, so retries during an SMS outage delay later messages.

## Final code
- `PayLink.API/Notifications/Contracts.cs`: `IPaymentObserver`
- `PayLink.API/Notifications/PaymentEventPublisher.cs`: the subject
- `PayLink.API/Notifications/NotificationQueue.cs`: in-process observer
- `PayLink.API/Notifications/RabbitMqNotifications.cs`: RabbitMQ observer and consumer

```csharp
foreach (var observer in observers)
{
    try { await observer.OnPaymentFinishedAsync(payment, ct); }
    catch (Exception ex) { logger.LogError(ex, "Observer failed for payment {Reference}", payment.PaymentReference); }
}
```

The payment module does not call `PublishAsync` yet (check before submitting).
