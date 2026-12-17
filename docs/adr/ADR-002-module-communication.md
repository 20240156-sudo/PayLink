# ADR-002: Hybrid Module Communication Strategy

## Status
Accepted — Direct interface-based communication is implemented for core operations. RabbitMQ infrastructure, publishers, and consumers are implemented for asynchronous Notifications and Reconciliation workflows. Full integration with persistent payment records remains pending.

## Context
PayLink contains modules with different communication requirements.

Core payment operations require immediate responses. Payment Processing communicates with Biller Integration to submit payments and receive outcomes. These interactions are handled through defined interfaces.

Notifications and Reconciliation can perform background work independently of the original request. Asynchronous messaging helps reduce direct runtime dependencies between these operations and their producers.

## Decision
Adopt a hybrid communication strategy.

### 1. Direct Interface-Based Communication
- Core modules communicate through defined interfaces and dependency injection.
- Payment Processing uses `IBillerAdapter` to communicate with biller integrations.
- Final biller outcomes are abstracted through `IBillerOutcomeSink`.
- Wallet and other core operations retain direct service communication where immediate results are required.

### 2. RabbitMQ for Asynchronous Workflows
Use RabbitMQ for asynchronous communication involving Notifications and Reconciliation.

- Notifications receive payment-finished events and pass them to `NotificationDispatcher`.
- Reconciliation receives settlement messages, compares settlement records with payment records, and generates reconciliation reports.
- Messages are published to durable queues.
- Consumers acknowledge successfully processed messages.
- Failed messages are rejected and routed to dead-letter queues.
- Persistent messages and publisher confirmations are enabled.

## Alternatives Considered

### Alternative 1: Direct Synchronous Calls for All Modules
**Advantages:**
- Simple to implement and debug.
- Immediate responses.
- No broker infrastructure required.

**Disadvantages:**
- Stronger runtime dependency between modules.
- A slow or unavailable downstream component can affect the caller.
- Background operations can increase payment request latency.

### Alternative 2: In-Process Event Bus
**Advantages:**
- Reduces direct dependencies between publishers and subscribers.
- Easier to introduce within a modular monolith.

**Disadvantages:**
- Events are not durable by default.
- Events can be lost if the application stops before processing them.
- Consumers cannot operate independently of the application process.

### Alternative 3: RabbitMQ
**Advantages:**
- Supports asynchronous message processing.
- Durable queues and persistent messages improve message reliability.
- Separates message producers from consumers.
- Dead-letter queues provide a place for messages that cannot be processed.

**Disadvantages:**
- Adds infrastructure and operational complexity.
- Requires handling duplicate delivery and idempotency.
- Introduces eventual consistency and monitoring responsibilities.

## Consequences

### Positive Consequences
- Core payment operations retain straightforward interface-based communication.
- Notifications and Reconciliation process work asynchronously.
- Message producers do not need to call consumer implementations directly.
- Failed messages can be isolated in dead-letter queues.
- The architecture supports future independent evolution of these modules.

### Negative Consequences
- RabbitMQ requires additional configuration, monitoring, and maintenance.
- Consumers must handle possible duplicate message delivery.
- Asynchronous workflows introduce eventual consistency.
- Dead-letter messages require monitoring and an operational recovery process.

## Implementation Status
- `IBillerAdapter` and `IBillerOutcomeSink` provide interface-based communication for biller operations.
- RabbitMQ connection and publishing infrastructure are implemented.
- Durable queues and corresponding dead-letter queues are declared.
- Publisher confirmations and persistent message properties are enabled.
- `RabbitMqPaymentObserver` publishes payment-finished events.
- `NotificationConsumer` processes payment-finished events through `NotificationDispatcher`.
- `ReconciliationConsumer` processes settlement messages and generates reports.
- An asynchronous reconciliation endpoint publishes settlement messages and returns an accepted response.
- The payment-record source currently uses `EmptyPaymentRecordSource`, which returns no payment records. Integration with the real payment module remains pending.
- Reconciliation reports are stored in memory and are lost when the application restarts.
- Message delivery is at least once; consumers must account for possible duplicate processing.