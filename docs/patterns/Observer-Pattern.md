# Observer Pattern — Payment Notifications

## 1. Overview

PayLink uses the Observer design pattern to decouple payment-event publishing from the components that react to payment outcomes.

When a payment finishes, the payment module can publish a `PaymentFinished` event. Registered observers receive the event and perform their respective actions without requiring the publisher to know their implementation details.

The implementation is located in:

- `PayLink.API/Notifications/Contracts.cs`
- `PayLink.API/Notifications/PaymentEventPublisher.cs`
- `PayLink.API/Notifications/RabbitMqNotifications.cs`
- `PayLink.API/Notifications/NotificationQueue.cs`
- `PayLink.API/Notifications/NotificationDispatcher.cs`
- `PayLink.API/Notifications/NotificationRegistration.cs`

## 2. Pattern Participants

| Participant | Implementation | Responsibility |
|---|---|---|
| Subject / Publisher | `PaymentEventPublisher` | Publishes payment events to registered observers. |
| Observer interface | `IPaymentObserver` | Defines the notification method `OnPaymentFinishedAsync`. |
| Concrete observer | `RabbitMqPaymentObserver` | Publishes payment events to RabbitMQ. |
| Concrete observer | `NotificationQueue` | Enqueues payment events for in-process background processing. |
| Event model | `PaymentFinished` | Carries payment reference, customer contact, outcome, and optional failure reason. |
| Notification processor | `NotificationDispatcher` | Sends notifications through registered channels and handles retries. |

## 3. Event Flow

The payment publisher receives a collection of `IPaymentObserver` implementations through dependency injection.

When `PublishAsync` is called:

1. The publisher iterates through its registered observers.
2. Each observer receives the `PaymentFinished` event.
3. If an observer fails, the exception is logged.
4. The publisher continues processing the remaining observers.

This design prevents an individual observer failure from directly failing the event-publishing operation.

## 4. Messaging Implementations

The application supports two notification event-processing configurations.

### RabbitMQ enabled

When `Messaging:Enabled` is true:

1. `RabbitMqPaymentObserver` is registered as the `IPaymentObserver`.
2. The observer publishes the event to the `payment.finished` RabbitMQ queue.
3. `NotificationConsumer` consumes the event.
4. The consumer forwards it to `NotificationDispatcher`.
5. The dispatcher sends notifications through the registered channels.

The RabbitMQ observer applies a five-second timeout to its publishing operation.

### RabbitMQ disabled

When `Messaging:Enabled` is false:

1. `NotificationQueue` is registered as the `IPaymentObserver`.
2. The observer writes the event to an in-process channel.
3. `NotificationWorker` reads events in the background.
4. The worker forwards each event to `NotificationDispatcher`.

The in-process queue is not durable. Events held only in memory can be lost if the application stops unexpectedly.

## 5. Notification Delivery and Retries

`NotificationDispatcher` handles delivery through registered `INotificationSender` implementations.

The current implementation:

- Supports SMS and Push sender registrations.
- Attempts delivery up to four times: one initial attempt and three retries.
- Waits for the configured retry delay between failed attempts.
- Processes notification channels in parallel.
- Returns a `DeliveryResult` for each channel.
- Marks a delivery as `Undelivered` after all attempts fail.

The current `LoggingSender` is a development placeholder. It logs messages rather than sending real SMS or push notifications.

## 6. Class Relationship

```mermaid
classDiagram
    class PaymentEventPublisher {
        +PublishAsync(payment)
    }

    class IPaymentObserver {
        <<interface>>
        +OnPaymentFinishedAsync(payment)
    }

    class RabbitMqPaymentObserver {
        +OnPaymentFinishedAsync(payment)
    }

    class NotificationQueue {
        +OnPaymentFinishedAsync(payment)
        +ReadAllAsync()
    }

    class NotificationConsumer {
        +HandleAsync(message)
    }

    class NotificationWorker {
        +ExecuteAsync()
    }

    class NotificationDispatcher {
        +DispatchAsync(payment)
    }

    class INotificationSender {
        <<interface>>
        +SendAsync(contact, message)
    }

    PaymentEventPublisher --> IPaymentObserver
    IPaymentObserver <|.. RabbitMqPaymentObserver
    IPaymentObserver <|.. NotificationQueue
    RabbitMqPaymentObserver --> NotificationConsumer : RabbitMQ event
    NotificationQueue --> NotificationWorker : In-process event
    NotificationConsumer --> NotificationDispatcher
    NotificationWorker --> NotificationDispatcher
    NotificationDispatcher --> INotificationSender
```

## 7. Benefits

- **Loose coupling:** The publisher depends on an observer interface rather than concrete notification implementations.
- **Extensibility:** Additional observers can be registered without changing the publisher implementation.
- **Failure isolation:** An observer exception is logged without preventing the publisher from attempting the remaining observers.
- **Flexible processing:** The application can use RabbitMQ or an in-process background queue.
- **Separation of concerns:** Event publishing, message consumption, and notification delivery are handled by separate components.

## 8. Current Implementation Limitations

- The payment event contract is defined in the Notifications module and must be agreed upon with the Payment module (Part A).
- The complete Payment Processing module is not included in the current repository snapshot. Integration of `PaymentEventPublisher` into the actual payment-completion flow must therefore be verified during team integration.
- The in-process queue is not durable.
- The current SMS and Push senders are logging placeholders, not production notification providers.

Therefore, the Observer Pattern infrastructure is implemented, but end-to-end integration with the final payment workflow and production notification providers remains subject to completion.