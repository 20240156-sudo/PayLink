# ADR-001: Hexagonal Modular Monolith with Future Evolution for Notifications and Reconciliation

## Context
PayLink integrates with multiple external billers (`ElectroCo`, `AquaCo`, and `TopUpNet`), each using different protocols and timing models (REST/JSON, XML, and asynchronous callbacks). In Phase 1 and Phase 2, we need a clean design and single deployable system that keeps core payment, wallet, and ledger rules isolated from external dependencies, while allowing **Notifications** and **Reconciliation** to evolve later into an event-driven or service-based style.

## Decision
- **Phase 1 & Phase 2:** Adopt a **Hexagonal Modular Monolith** architecture. Core business logic (payments, state machine, double-entry ledger, fraud/limit checks) sits at the center behind clear ports, while database persistence, external billers, and notification channels are implemented as interchangeable adapters—deployed together as a single unit.
- **Future Evolution:** Evolve at least **Notifications** and **Reconciliation** toward an **event-driven** or **service-based** style in later phases once the core monolith is proven.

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
  - Clear module boundaries to evolve Notifications and Reconciliation to event-driven or service-based later.
- **Cons:**
  - Requires more upfront interfaces/ports and mapping boilerplate than a quick CRUD monolith.
  - Requires team discipline to respect module boundaries and avoid direct cross-module database shortcuts.
