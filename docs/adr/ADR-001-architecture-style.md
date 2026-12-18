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

| Criterion | Hexagonal modular monolith (chosen) | Microservices | Plain layered monolith |
|---|---|---|---|
| Money consistency (hold, charge, ledger in one transaction) | One database transaction | Distributed transactions or sagas | One database transaction |
| Adding a biller | New adapter plus configuration | New adapter, possibly a new service | Edits spread across layers |
| Performance (100 payments/s target) | In-process calls | Network hop per call | In-process calls |
| Availability | Single deployable; mitigated by health checks and rollback | Failure isolation per service | Single deployable |
| Modifiability | Ports and adapters keep biller details out of the core | High, but with high operational cost | Low: business rules and persistence couple |
| Operational cost for a student project on one laptop | Low | High (discovery, many images, tracing) | Low |

### Microservices
Rejected: it would force distributed transactions around wallet holds and payments and add infrastructure the project does not need.

### Layered monolith
Rejected: without enforced ports, biller protocols and persistence leak into business rules, which breaks the "adding a biller touches only Biller Integration" target.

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
- Modular structure: `PayLink.Wallet` (accounts, wallet, fees, fraud, catalog) and `PayLink.API` (payment core, billers, notifications, reconciliation).
- Biller communication uses the `IBillerAdapter` abstraction.
- Notifications and Reconciliation run through RabbitMQ consumers (docker compose service `rabbitmq`).
- Reconciliation reads Payment Core records from PostgreSQL and persists reports in `reconciliation_report`; the in-memory store is only a fallback when no connection string is set.
- Docker Compose defines the full local stack; `scripts/deploy.sh` deploys with a health check and rollback.
