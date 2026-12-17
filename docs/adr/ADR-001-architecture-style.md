# ADR-001: Hexagonal Modular Monolith Architecture

## Status
Accepted — Implemented as the main architectural style for Phase 1 and Phase 2.

## Context
PayLink integrates with multiple external billers (`ElectroCo`, `AquaCo`, and `TopUpNet`), each using different protocols and communication patterns, including REST/JSON, XML, and asynchronous callbacks.

The system also contains core business modules such as Payment Processing, Wallet, Ledger, Notifications, and Reconciliation.

The architecture must isolate business rules from external dependencies while keeping deployment and maintenance manageable for the university project.

## Decision
Adopt a **Hexagonal Modular Monolith** architecture.

- Core business logic is organized into modules with clear responsibilities.
- External biller integrations are accessed through interfaces such as `IBillerAdapter`.
- Infrastructure concerns, including database access, messaging, and external integrations, are kept behind appropriate abstractions.
- The application is deployed as a single system using Docker Compose.
- Notifications and Reconciliation use RabbitMQ for asynchronous processing, while core payment and wallet operations retain direct interface-based communication.

## Rationale
- **Separation of Concerns:** Business logic is separated from infrastructure and external service protocols.
- **Multiple Biller Integrations:** New billers can be integrated through adapters without changing the core payment flow.
- **Testability:** Interfaces allow modules to be tested with mock implementations.
- **Deployment Simplicity:** A single deployable application avoids the operational overhead of microservices.
- **Selective Asynchronous Processing:** RabbitMQ supports background notification and reconciliation workflows without introducing messaging into every module.

## Alternatives Considered

### Microservices Architecture
Rejected because it introduces distributed transactions, service discovery, deployment complexity, and additional infrastructure that are unnecessary for the current project scope.

### Traditional Layered Monolith
Rejected because insufficient module boundaries could tightly couple business rules, persistence, and external integrations.

## Consequences

### Positive Consequences
- Clear separation between business logic and external dependencies.
- Easier automated testing and maintenance.
- Simpler deployment than a distributed microservices architecture.
- Clear module boundaries support future independent evolution.
- Asynchronous processing is available for Notifications and Reconciliation.

### Negative Consequences
- Requires discipline to maintain module boundaries.
- Introduces additional interfaces and mapping code.
- RabbitMQ adds infrastructure and operational responsibilities.
- Future extraction of modules requires careful handling of data ownership and communication contracts.

## Implementation Status
- The application follows a modular structure.
- Biller communication uses the `IBillerAdapter` abstraction.
- RabbitMQ infrastructure and asynchronous consumers are implemented for Notifications and Reconciliation.
- Docker Compose defines the local application environment.
- Reconciliation currently uses an empty payment-record source placeholder; integration with real payment records remains pending.
- Reconciliation reports are currently stored in memory and are not persistent across application restarts.