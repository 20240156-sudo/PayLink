 feature/d-devops-architecture
# Architecture Decisions

The decisions are documented separately to keep their context, alternatives, trade-offs, and consequences clear.

## Architecture Decisions

| ADR | Decision | File |
|---|---|---|
| ADR-001 | Hexagonal Modular Monolith Architecture | [ADR-001-architecture-style.md](adr/ADR-001-architecture-style.md) |
| ADR-002 | Hybrid Module Communication Strategy | [ADR-002-module-communication.md](adr/ADR-002-module-communication.md) |
| ADR-003 | Module-Level Data Ownership | [ADR-003-data-ownership.md](adr/ADR-003-data-ownership.md) |

## Scope

These decisions define the current architectural direction of PayLink, including its application structure, communication between modules, and ownership of data.

Future architectural changes should be documented as additional ADRs.

# ADR-001: Modular Monolith with Selective Event-Driven Architecture

## Context

PayLink integrates with multiple external billers (`ElectroCo`, `AquaCo`, and `TopUpNet`), each using different protocols and timing models (REST/JSON, XML, and asynchronous callbacks). We need a clean design and a single deployable system that keeps core payment, wallet, and ledger rules isolated from external dependencies, while allowing Notifications and Reconciliation to use event-driven communication in Phase 2.

## Decision

- **Phase 1 and Phase 2:** Adopt a **Hexagonal Modular Monolith** architecture. Core business logic sits behind clear ports, while database persistence, external billers, and notification channels are implemented as adapters.
- **Phase 2:** Use event-driven communication for **Notifications** and **Reconciliation** through RabbitMQ, while keeping the overall application modular.
- **Selective evolution:** Wallet and Billers retain their direct service/adapter communication rather than introducing unnecessary messaging dependencies.

## Rationale

- **Multiple Biller Integrations:** Separating core business rules from external biller protocols via ports and adapters (`BillerAdapter`) makes it straightforward to integrate `ElectroCo`, `AquaCo`, and `TopUpNet`—or add new billers later—without changing core payment logic.
- **Easier Testing & Maintenance:** Isolating the domain from external services and the database allows fast unit/integration testing with mock adapters and safer refactoring.
- **Single Deployment:** Keeping a single deployment in Phase 2 avoids premature distributed-system complexity while preserving clean module boundaries for future extraction.

## Alternatives Considered

- **Microservices from Day 1:** Rejected due to premature operational overhead, distributed transaction complexity, and higher deployment/debugging effort before domain boundaries stabilize.
- **Unstructured / Traditional Layered Monolith:** Rejected because tighter coupling between business logic, database models, and external biller formats would make testing and later extraction of Notifications and Reconciliation harder.

## Consequences

- **Pros:**
  - Clean separation between core domain logic, database persistence, and external biller adapters.
  - Easier automated testing and safer future modifications.
  - Single, straightforward deployment in Phase 2 with strong consistency for wallet holds and ledger entries.
  - Clear module boundaries for event-driven communication in Notifications and Reconciliation during Phase 2.
- **Cons:**
  - Requires more upfront interfaces/ports and mapping boilerplate than a quick CRUD monolith.
  - Requires team discipline to respect module boundaries and avoid direct cross-module database shortcuts.

---

# ADR-002: RabbitMQ for Notifications and Reconciliation

## Context

PayLink needs to process notifications and reconciliation activities without making the main payment flow wait for these operations. These activities can be handled asynchronously after relevant payment events occur.

At the same time, not every component needs message-based communication. Wallet operations and biller integrations require direct service or adapter interactions as part of the payment flow.

## Decision

Use **RabbitMQ** as the message broker for event-driven communication involving the Notifications and Reconciliation modules in Phase 2.

- Notifications consume relevant events and process notification tasks asynchronously.
- Reconciliation consumes relevant events and performs reconciliation-related processing independently.
- Wallet operations continue using direct service communication.
- Biller integrations continue using direct adapter calls.
- TopUpNet continues to communicate its final payment result through the HTTP callback endpoint.

## Rationale

- **Asynchronous Processing:** Notifications and Reconciliation can process events without blocking the main payment request.
- **Loose Coupling:** The modules communicate through messages instead of depending directly on each other's internal implementation.
- **Independent Processing:** Message consumers can process their tasks independently of the component that produced the event.
- **Clear Responsibilities:** RabbitMQ is limited to the modules that benefit from asynchronous event-driven communication instead of being introduced into every component.

## Alternatives Considered

- **Direct HTTP Communication:** Rejected for Notifications and Reconciliation because the producer would need to call the receiving component directly and could become dependent on its availability.
- **In-Process Events:** Considered simpler, but they do not provide the same broker-based communication and independent message consumption.
- **Other Message Brokers:** Other brokers could provide similar capabilities, but RabbitMQ was selected for the project's messaging requirements.

## Consequences

- **Pros:**
  - Notifications and Reconciliation can process events asynchronously.
  - Reduced direct coupling between these modules.
  - RabbitMQ provides a central messaging mechanism for the selected modules.
- **Cons:**
  - Introduces additional infrastructure and configuration.
  - Requires handling message failures, retries, and duplicate delivery.
  - Requires monitoring and maintaining the message broker.
  - Eventual consistency must be considered for operations processed asynchronously.

---

# ADR-003: Docker Compose for Local Development and Integration

## Context

PayLink consists of multiple components that need to communicate during development and integration testing. These include the API, PostgreSQL database, and Mock Billers service.

Starting and configuring each component manually can make local setup inconsistent and difficult for team members to reproduce.

## Decision

Use **Docker Compose** to define and run the application's local development and integration environment.

The Compose configuration manages the following services:

- **API:** The main PayLink application.
- **Mock Billers:** Simulates external biller integrations for development and testing.
- **PostgreSQL:** Provides the database service.

**Planned:** RabbitMQ is not part of the current Compose configuration. It will be added when the Notifications and Reconciliation messaging integration is implemented.

Use Dockerfiles to build the runnable application components and Compose healthchecks and service dependencies where appropriate to manage startup readiness.

## Rationale

- **Consistent Environment:** Team members can run the same services using a shared configuration.
- **Simpler Setup:** Multiple services can be started and managed together rather than configured manually.
- **Integration Testing:** The API can communicate with the database and Mock Billers using the service names defined in the Compose network.
- **Reproducibility:** Dockerfiles and Compose configuration document how the development environment is built and connected.

## Alternatives Considered

- **Manual Local Execution:** Rejected because each team member would need to install, configure, and start the dependencies separately.
- **Kubernetes:** Not selected for local development because it introduces additional operational complexity beyond the needs of this project.
- **Separate Containers Without Compose:** Possible, but it would require manually managing container creation, networking, and startup dependencies.

## Consequences

- **Pros:**
  - Consistent local development environment across team members.
  - Easier startup and management of dependent services.
  - Simplified integration testing between the API, database, and Mock Billers.
  - Infrastructure configuration is maintained alongside the application code.
- **Cons:**
  - Requires Docker to be installed and running.
  - Requires maintaining Dockerfiles, environment variables, and Compose configuration.
  - Local container configuration may need additional changes before production deployment.
 main
