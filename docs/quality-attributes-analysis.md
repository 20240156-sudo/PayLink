# PayLink Quality Attributes Analysis

Architecture: hexagonal modular monolith, with notifications and reconciliation over RabbitMQ.

| Quality | Mechanism | Evidence | Gap |
|---|---|---|---|
| Correctness | Idempotency keys, wallet holds | Tests for repeated idempotency key, repeated hold and concurrent holds | Payment flow is not wired in the running API, so no end-to-end proof |
| Performance | Background notifications and reconciliation | Not measured | 100 payments/second load test is not run |
| Resilience | One adapter per biller; retries; dead-letter queues | Biller isolation and notification retry tests | No outbox: an event is lost if the broker is down |
| Modifiability | `IBillerAdapter`, factory, fee strategies, observers | Factory extensibility tests | A new-biller Git diff is still to be recorded |
| Auditability | `IAuditLog` stored in the database | Implementation exists | Not verified for 100% of money movements |
| Testability | Interfaces and test doubles; coverage in CI | Domain-logic line coverage: [ ] % (CI run on `main`, link: [ ]) | Confirm the domain figure in the latest CI artifact |
| Availability | Health checks and deploy rollback | Health endpoints checked locally | Single host; rollback does not undo database migrations |

## Trade-offs
- One deployable API is simple to run, but the API and its host are a single point of failure and scale together.
- RabbitMQ keeps slow work off the request, at the cost of duplicate delivery and eventual consistency.
- Adapters and interfaces make billers easy to add, at the cost of more code.

## Known limits
The payment record source for reconciliation is a placeholder, and reconciliation reports are kept in memory.
