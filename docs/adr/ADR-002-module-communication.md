# ADR-002: Hybrid Module Communication Strategy

## Status
Accepted — RabbitMQ infrastructure and API connection are implemented and verified. Event publishers, consumers, and Notifications/Reconciliation workflows are not yet implemented.
## Context
PayLink contains modules with different communication requirements.

Core payment operations require immediate responses. For example, Payment Processing needs to communicate with the Biller Integration module to submit a payment and receive its current result. These interactions are better handled through clearly defined interfaces.

Other operations, such as sending notifications and processing reconciliation activities, do not always need to happen during the original payment request. Performing them asynchronously can reduce coupling and improve system responsiveness.

The architecture must support both immediate communication and asynchronous processing without introducing unnecessary distributed-system complexity.

## Decision
Adopt a hybrid communication strategy:

1. **Direct Interface-Based Communication for Core Operations**
   - Core modules communicate through defined interfaces and dependency injection.
   - Payment Processing communicates with Biller Integration through the `IBillerAdapter` abstraction.
   - Final biller outcomes are passed through the `IBillerOutcomeSink` abstraction.
   - This keeps the core payment flow straightforward and allows implementations to be replaced or tested independently.

2. **RabbitMQ for Notifications and Reconciliation**
   - Use RabbitMQ as the planned message broker for asynchronous communication involving Notifications and Reconciliation.
   - Events can be published when relevant business activities occur, allowing these modules to process work independently.
   - RabbitMQ integration is a future implementation step and must not be considered operational in the current deployment.

## Alternatives Considered

### Alternative 1: Direct Synchronous Calls for All Modules
Every module communicates with other modules through direct method calls or HTTP requests.

**Advantages:**
- Simple to implement and debug.
- Immediate responses.
- No message broker infrastructure required.

**Disadvantages:**
- Stronger runtime dependency between modules.
- A slow or unavailable downstream module can affect the caller.
- Background operations can increase the response time of payment requests.

### Alternative 2: In-Process Event Bus
Modules publish and subscribe to events through an event bus running inside the application process.

**Advantages:**
- Reduces direct dependencies between publishers and subscribers.
- Easier to introduce than an external broker.
- Suitable for asynchronous internal workflows within one running process.

**Disadvantages:**
- Events are not durable by default.
- Events can be lost if the application stops before processing them.
- Does not independently scale consumers.

### Alternative 3: RabbitMQ Message Broker
Modules communicate asynchronously through durable messages and queues.

**Advantages:**
- Reduces runtime coupling between producers and consumers.
- Supports independent message processing and retries.
- Allows Notifications and Reconciliation to evolve independently.

**Disadvantages:**
- Adds infrastructure and operational complexity.
- Requires handling duplicate delivery and idempotency.
- Introduces eventual consistency and additional monitoring requirements.

## Consequences

### Positive Consequences
- Core payment operations retain straightforward request-response communication.
- Notifications and Reconciliation can evolve toward asynchronous processing.
- Interfaces make core module dependencies easier to test and maintain.
- Future module extraction becomes easier.

### Negative Consequences
- The architecture requires clear rules about which communication mechanism each module should use.
- RabbitMQ introduces additional deployment, monitoring, retry, and failure-handling responsibilities when implemented.
- Asynchronous workflows require idempotent consumers and careful handling of eventual consistency.

## Implementation Status
- Interface-based biller communication is implemented through `IBillerAdapter`.
- Final biller outcome communication is abstracted through `IBillerOutcomeSink`.
- RabbitMQ infrastructure is included in Docker Compose.
- RabbitMQ connection configuration and API health check are implemented and verified.
- Event publishers, consumers, and the actual Notifications/Reconciliation workflows remain pending agreement on event contracts and implementation.