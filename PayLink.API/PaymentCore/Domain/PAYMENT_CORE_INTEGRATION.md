# Part A – Payment Core Integration Status

## Actual dependencies used

| Part A operation | Actual implementation | Integration adapter |
|---|---|---|
| Fraud validation / daily reservation | `PayLink.Wallet.Application.Fraud.FraudService` | `FraudPaymentCheckerAdapter` |
| Fee calculation | `PayLink.Wallet.Application.Fees.PaymentFeeCalculator` | `FeePaymentCalculatorAdapter` |
| Wallet lookup / hold / release / settlement | `PayLink.Wallet.Infrastructure.EfWalletGateway` | `WalletPaymentGatewayAdapter` |
| Biller catalog and required subscriber fields | `PayLink.Wallet.Infrastructure.EfBillerCatalog` | `PaymentBillerContextResolver` |
| ElectroCo / AquaCo / TopUpNet | Part C `IBillerAdapter` implementations and `BillerAdapterFactory` | `BillerGatewayAdapter` |
| TopUpNet callbacks and final biller outcomes | Part C callback endpoint | `PaymentLookup` and `PaymentBillerOutcomeSink` |

## End-to-end processing order

1. Validate the request and claim the persistent idempotency key.
2. Resolve the active biller, service and required subscriber fields from Part B's catalog; verify a real Part C adapter exists before reserving money.
3. Run Part B fraud checks and daily-limit reservation.
4. Calculate the actual fee from Part B's fee strategy.
5. Persist the Part A payment and hold the bill amount plus fee through Part B's EF-backed wallet gateway.
6. Call Part C's adapter selected by `BillerAdapterFactory`; Part A contains no individual biller protocol logic.
7. On confirmation, settle the hold and record fee income through Part B.
8. On definitive refusal, release the hold; only after confirmation does Part A transition through `Failed` to `Refunded`.
9. On timeout / accepted / uncertain result, keep the payment `Unknown`, retain held funds and enqueue status-only requery. The worker never repeats the biller Pay operation.
10. A final callback or status result updates the payment and the stored idempotency response.

## Persistence

- Part B's `WalletDbContext` EF migrations are applied at application startup.
- Part A payment and idempotency records use PostgreSQL tables in the same database and connection. The A-owned table bootstrap is idempotent and is also documented in `docs/sql/payment-core-postgresql.sql`.
- Payment records include biller, customer, fee, contact, idempotency references and a persisted `biller_submitted` marker.
- On startup, unresolved `Unknown` payments that were submitted to a biller are re-enqueued for status-only reconciliation; a wallet hold that is uncertain before biller submission is not queried at the biller.

## Known limitations requiring team agreement / runtime verification

- The A-owned PostgreSQL tables are currently created by an idempotent SQL bootstrap, not by a versioned EF Core migration. A formal A migration should replace this bootstrap before production deployment.
- Part B's velocity tracker and daily-limit reservation store are currently in-memory implementations. Wallet ledger, payment and idempotency records are PostgreSQL-backed, but fraud counters/reservations do not survive process restart.
- Part C's callback deduplication log and Part D's reconciliation report store remain in-memory. Payment/wallet operations are idempotent, but durable callback audit and report storage are still needed for restart-safe operations.
- Payment state and wallet ledger are persisted in separate operation boundaries. Wallet operations use Part B's own PostgreSQL transaction and idempotent operation reference; A persists the resulting payment state afterward. This is a recoverable saga, not one atomic cross-module transaction.
- The project currently has no ASP.NET authentication/authorization middleware. Part B's login endpoint returns a user/role but does not issue an authenticated principal; payment reads and admin reconciliation routes must be protected before deployment.
- The integration tests require PostgreSQL via `ConnectionStrings__Default`. They are skipped when no connection string is supplied.
- Local execution, restore, build, test, migration, API startup, Swagger and coverage were not executable in the authoring environment because the .NET SDK/runtime and Docker CLI were unavailable. Do not treat this code review as runtime verification.
