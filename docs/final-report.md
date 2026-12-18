# PayLink Phase 2: Final Report

**Team:** Habiba Abohamda (A), Sama Khaled (B), Aseel Mohammed Hatem (C), Shrouk Hany Sabry (D) | **Tag:** `final` | **Commit:** `[SHA]`

> Draft assembled from the repository documents. Items in `[ ]` need real evidence (CI run, measured numbers). Keep the PDF at 15 pages or less. Remove this note before submitting.

## 1. Project overview

PayLink is a backend for paying electricity, water, mobile and internet bills from a digital wallet in Egypt. It holds customers' money, so correctness comes first: no double charge, no negative balance, and no refund unless the biller is known not to have the payment.

Billers: ElectroCo (REST/JSON), AquaCo (XML over HTTP) and TopUpNet (asynchronous with a callback) run as mock services. NetCo (batch) was optional and is not built. Stack: C# on .NET 10, ASP.NET Core, PostgreSQL 17, RabbitMQ, Docker Compose, GitHub Actions.

**Who led what (roles rotated: nobody repeated a Phase 1 role)**

| Part | Member | Phase 1 role | Phase 2 area |
|---|---|---|---|
| A | Habiba Abohamda | Design | Payment core: lifecycle, idempotency, orchestration (State) |
| B | Sama Khaled | Requirements | Wallet, fees, fraud, catalog, audit, migrations (Strategy, Chain of Responsibility) |
| C | Aseel Mohammed Hatem | DevOps | Billers, timeouts, retries, callbacks, ElectroCo v2 (Adapter/Factory, Command) |
| D | Shrouk Hany Sabry | Requirements lead | Compose, pipeline, deployment, RabbitMQ notifications and reconciliation, ADRs (Observer) |

## 2. Architecture

**Style (ADR-001).** A hexagonal modular monolith: one deployable API, with business modules behind interfaces and external systems (billers, database, broker) behind adapters. Rejected: microservices from the start (too much operational cost for the team) and an unstructured layered monolith (billers would leak into the payment code).

**Communication (ADR-002).** Hybrid. Core operations (payment to wallet to biller) use direct interface calls because they need an immediate answer. Notifications and reconciliation run over RabbitMQ: durable queues, persistent messages, publisher confirmations, acknowledgements and dead-letter queues. Delivery is at least once, so consumers must tolerate duplicates.

**Data ownership (ADR-003).** One PostgreSQL database with logical ownership: each module owns its tables and others reach them only through that module. Rejected: unrestricted shared access (tight coupling) and a database per module (cross-table transactions become hard).

**Modules.** Accounts and Wallet, Biller Catalog, Payment Processing (`PaymentCore`), Biller Integration (`Billers`), Fees and Commissions, Notifications, Fraud Checks, Reconciliation. See `docs/architecture-overview.mmd`.

**Payment flow (Part A).** Validate, claim the idempotency key, fraud check, fee calculation, create the payment, hold funds, send to the biller, then handle the outcome: confirmed (settle the hold, `Completed`), refused (release the hold, `Failed` then `Refunded`), no answer or pending (`Unknown`, funds stay held, never refunded automatically). A final event is published after `Completed`, `Failed` or `Refunded`.

**Quality attributes.** Detail in `docs/quality-attributes-analysis.md`: correctness (idempotency, holds, concurrency tests), resilience (one adapter per biller, timeouts, dead-letter queues), modifiability (adding a biller needs an adapter, a module and configuration), availability (health checks, rollback script), auditability (audit log). Performance: `[measured result from docs/performance-test.md, or "not measured"]`.

## 3. Design patterns

| Pattern | Problem | Folder | Note |
|---|---|---|---|
| Adapter | Three billers with three protocols behind one interface | `PayLink.API/Billers/` | `docs/part-c-pattern-note-adapter-factory.md` |
| Factory | Pick the right adapter (and fee engine) without conditionals | `PayLink.API/Billers/BillerAdapterFactory.cs`, `PayLink.Wallet/Application/Fees.cs` | same note |
| Strategy | Fixed, percentage and tiered fees | `PayLink.Wallet/Application/` | `docs/patterns/strategy.md` |
| Observer | An SMS outage must never fail a payment | `PayLink.API/Notifications/` | `docs/patterns/observer.md` |
| State | Only the lifecycle transitions allowed by the brief | `PayLink.API/PaymentCore/Domain/` | `docs/patterns/state.md` |
| Chain of Responsibility | Fraud rules applied one after another | `PayLink.Wallet/Application/Fraud.cs` | `docs/patterns/chain-of-responsibility.md` |
| Command | A status re-query as a schedulable operation | `PayLink.API/Billers/` (`RequeryBillerCommand.cs`) | code only |

Honest notes: the biller contracts are the team's own mock contracts; the notification providers have no endpoint configured, so real SMS or push delivery is not verified.

## 4. Hard cases

| # | Situation | Test |
|---|---|---|
| 1 | Same payment sent twice | `SameIdempotencyKey_ShouldReturnOriginalPayment_WithoutDuplicateBillerCall` |
| 2 | ElectroCo answers after 12 s | `BillerTimeout_ShouldKeepFundsHeld_AndBecomeUnknown`, `Pay_WhenBillerDoesNotAnswerInTime_ReturnsTimeout` |
| 3 | AquaCo refuses with a code | `Pay_WhenBillerRefusesWithCode_ReturnsRefusedWithClearReason`, `RefusedPayment_ShouldReleaseFunds_AndBecomeRefunded` |
| 4 | Two payments at once, balance covers one | `ConcurrentHolds_NeverSpendMoreThanTheBalance` (database test) |
| 5 | SMS provider down | `SmsDown_IsRetriedThreeTimes_ThenUndelivered`, `PublishingPayment_DoesNotWaitForSms` |
| 6 | TopUpNet calls back twice | `DuplicateSuccessCallback_CompletesOnce_AndSecondIsIgnored` |
| 7 | Settlement lists a Failed payment | `FailedPaymentInSettlementFile_IsFlagged` |
| 8 | New biller added | `NewBiller_IsUsableWithoutChangingFactory` |

Source: `docs/hard-cases-test-matrix.md`. Case 3 has no single test that checks the customer message contains the reason: `[fixed? yes/no]`.

## 5. Tests, coverage and TDD

- Command: `dotnet test PayLink.slnx --configuration Release --collect:"XPlat Code Coverage" --settings PayLink.Tests/coverlet.runsettings`
- Latest CI run: `[link]`; commit `[SHA]`; total `[ ]`, passed `[ ]`, failed `[ ]`, skipped `[ ]`.
- Domain-logic line coverage (CI gate, minimum 70): `[ %, from the "Domain-logic coverage gate" step]`. The scope is `Domain` and `Application` code in both test projects, migrations excluded. Do not quote the older 18.27% (all code) or the 71.2% / 90.61% figures unless they match the latest run.
- Per module (local, from each owner's notes): Part C billers 78.80% (275 of 349 lines); Part A payment core 94.99% for domain and application, 76.82% for the whole module `[confirm with the final run]`.
- Database tests need `ConnectionStrings__Default`; they are skipped without it. CI provides PostgreSQL, so the CI run is the proof: `[confirm none skipped]`.

**TDD evidence** (`docs/tdd-evidence.md`): ElectroCo timeout (`e8f5408`, `6d64e72`, `7828206`); registration with hashed password (`b2c5da1`, `f6d7b8d`); login with roles and blocked accounts (`24f5b2f`, `e4b7bd1`); Part A: `[add when a red/green/refactor sequence exists]`.

## 6. Pipeline and deployment

**Pipeline** (`.github/workflows/ci.yml`), on every push and pull request: restore, lint (`dotnet format --verify-no-changes`), a check that forbids `float`/`double` money types, Release build, EF migrations on a PostgreSQL service, tests with coverage, a domain-coverage gate at 70%, coverage artifact upload, and Docker image builds for the API and the mock billers.

**Deployment.** On `main`, a job on a self-hosted runner runs `scripts/deploy.sh`: build images tagged with the commit, `docker compose up --wait`, then check `/health` and `/health/rabbitmq`. If the check fails, it restarts the last tag that passed (stored in a file). A first deployment has no previous tag, so there is nothing to roll back to. Rollback does not undo database migrations.

**Compose services:** `api`, `db` (PostgreSQL 17), `rabbitmq`, `mockbillers`, each with a health check. Run: copy `.env.example` to `.env`, then `docker compose up -d --build`.

**Deployment comparison** (`docs/deployment-comparison.md`): local Docker Compose (no cloud cost, single point of failure) against Render (about 20 USD a month, simplest) and Azure Container Apps (about 38 USD, automatic scaling, most configuration). Cloud options were evaluated, not deployed. Evidence of the local run: `[screenshot or log link: green main run, deploy job, health check, rollback]`.

## 7. ElectroCo v2 change

Field names, amount in piasters and signed requests changed. Only ElectroCo files changed (adapter, module, mock, configuration and its tests); the exact list is in `docs/part-c-biller-integration-and-reliability-report.md`: `PayLink.API/Billers/ElectroCoAdapter.cs`, `ElectroCoModule.cs`, `PayLink.API/appsettings.json`, `PayLink.MockBillers/ElectroCoMock.cs`, and three test files. The v2 field names and signing method are the team's mock contract, not an official specification.

## 8. Lessons about AI

Numbers come from `docs/prompt-log.md`. Snapshot before the missing entries were added: 17 entries in total; Phase 2 entries: C 3, D 6, A 0, B 0. `[recount after A, B and D finish: total, accepted, fixed, rejected]`.

- **Where AI helped:** first drafts of Docker, RabbitMQ and adapter code; reviews against the brief; documentation structure. `[add one number from the log]`
- **Where it failed or needed fixing:** unrelated user stories and padded answers (Phase 1); outdated architecture notes that treated finished work as pending; an Observer answer that did not stop duplicate or lost messages; several unrelated classes put in one file. `[add the count of fixed/rejected entries]`
- **What we would repeat:** check every AI claim against the code and a real run before writing it down; state gaps openly instead of presenting them as finished.

Per-person lessons: `docs/ai-lessons-part-c.md`, `docs/ai-lessons-part-d.md`, `[A]`, `[B]`.

## 9. Known limitations

- **Retry of Unknown payments:** the retry runner exists and is tested but `[is / is not]` started by the payment flow `[update after decision]`.
- **Bill inquiry (FR-8):** `[implemented / not implemented]`.
- Reconciliation reports are stored `[in memory / in the database: confirm]`; notifications have no transactional outbox, so an event can be lost if the broker is down at publish time.
- Notification providers have no endpoint configured; admin endpoints use a shared `X-Admin-Key`, not full authentication.
- Not built: FR-21 (unblock), FR-24 (edit fees and limits live), FR-27, FR-28, NetCo. The catalog assigns internet services to NetCo, which has no adapter or mock, so internet bills `[cannot be paid: confirm the preflight result]`.
- Performance target (100 payments per second for one minute): `[measured / not measured]`.
- Cloud deployment not done. Biller contracts are placeholders.

## 10. Conclusion

`[2 to 3 sentences, written after the items above are filled: what was delivered, what was verified, what remains.]`

## Appendix: evidence links

ADRs (`docs/adr/`), diagrams (`docs/design/`, `docs/architecture-overview.mmd`), pattern notes (`docs/patterns/`), `docs/hard-cases-test-matrix.md`, `docs/tdd-evidence.md`, `docs/deployment-comparison.md`, `docs/quality-attributes-analysis.md`, `docs/openapi.json`, `docs/prompt-log.md`, CI run `[link]`, coverage artifact `[link]`.
