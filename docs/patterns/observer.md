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
Tool: Claude (Sonnet 5.5), 18 December 2026. This review was run after the Observer had been implemented.

**Prompt**
> Act as a .NET reviewer. Refactor the "Code before" method using the Observer pattern so an SMS outage never fails the payment. Explain the risks of your solution.

**Answer**
```csharp
public interface IPaymentObserver
{
    Task OnPaymentFinishedAsync(PaymentFinished payment, CancellationToken ct = default);
}

public async Task FinishAsync(Payment payment)
{
    payment.Complete();
    var finished = new PaymentFinished(payment.Reference, payment.Phone, PaymentOutcome.Completed);
    await _publisher.PublishAsync(finished);
}
```
The publisher calls each observer and catches its errors. The observer only queues the event, and a background consumer sends SMS and push with retries.

Risks: an event can be lost if publishing fails, a message can be delivered twice, and slow retries can delay later messages.

## Critique
- Catching errors protects the payment, but a broker outage loses the notification. An outbox is needed.
- The answer names duplicate delivery but does not prevent it.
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

Known limitation: `PaymentOrchestrator` publishes through `IPaymentEventPublisher`, which was not connected to this publisher when last checked.