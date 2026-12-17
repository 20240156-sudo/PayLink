# PayLink Quality Attributes Analysis

This document distinguishes implemented mechanisms from acceptance evidence. A feature is not marked verified until its corresponding test or measurement has actually been executed.

## NFR-01 — Correctness

**Requirement:** Zero double charges in duplicate-payment tests and zero negative balances in concurrent-payment tests.

**Current status:** Not verifiable in this repository snapshot. The Accounts/Wallet/Ledger and Payment Processing modules are not present, so duplicate payment and concurrent balance behavior cannot yet be tested end-to-end. The biller callback handler has focused duplicate/conflict tests, but those do not prove wallet-level exactly-once money movement.

## NFR-02 — Performance

**Requirement:** Sustain at least 100 payments/second for one minute against mock billers.

**Evaluation plan:** Run a load test against the completed payment endpoint and mock biller services. Record achieved throughput, latency percentiles, error rate, and resource use.

**Current status:** Not verified. This snapshot has biller adapter endpoints and mock biller services, but no end-to-end payment processing endpoint that performs the complete payment lifecycle. A throughput test against a health or adapter-only endpoint would not prove the stated requirement and is therefore not presented as NFR-02 evidence.

## NFR-03 — Resilience

**Requirement:** Failure of one biller must not prevent payments to other billers.

**Implemented mechanisms:**
- Each biller has an independent `IBillerAdapter` implementation.
- Biller-specific HTTP handling and timeout translation are contained within each adapter.
- The factory selects adapters by biller code.

**Automated evidence:** `BillerFactoryTests.FailureOfOneBiller_DoesNotAffectOtherBillers` uses separate HTTP handlers for ElectroCo, AquaCo, and TopUpNet. AquaCo returns an HTTP 503 while the other adapters still return their expected results.

**Current status:** Verified locally. The Release test suite completed successfully with 38 passed and 0 failed tests, including the adapter-isolation test. GitHub Actions verification for the latest commit remains pending. This test verifies adapter-level isolation, not a full wallet/payment workflow under production load.

## NFR-04 — Modifiability

**Requirement:** Adding a biller changes only the Biller Integration module and configuration.

**Implemented mechanisms:**
- `IBillerAdapter` isolates protocol-specific behavior.
- `BillerAdapterFactory` resolves adapters without hard-coded biller branches.
- Module registration discovers `IBillerModule` implementations through dependency injection.

**Automated evidence:** `BillerFactoryTests.NewBiller_IsUsableWithoutChangingFactory` and `AddBillers_FindsAllThreeBillerModulesFromConfiguration` verify factory extensibility and registration.

**Current status:** The structural tests exist. The formal acceptance evidence—a Git diff from a dedicated new-biller change showing only integration and configuration files—still requires a separately recorded change.

## NFR-05 — Auditability

**Requirement:** Every money movement has an audit record containing who, when, and why.

**Current status:** Blocked by the absence of Accounts/Wallet/Ledger and Payment Processing modules in this repository snapshot. Implementing an isolated audit store before the ledger contract is available would not prove that every ledger operation is audited. The audit interface and transaction boundary must be agreed with the Wallet/Ledger owner before implementation.

## NFR-06 — Testability

**Requirement:** At least 70% line coverage on domain logic.

**Current status:** The repository includes Coverlet configuration that excludes generated `obj` sources and the CI workflow uploads Cobertura coverage. A previous local run reported 75.78% line coverage across the then-instrumented API code after excluding generated files. This is overall coverage for the available API code, not coverage of a separate domain layer. Re-run CI after the latest changes and evaluate domain coverage once the domain module is present.

## NFR-07 — Precision

**Requirement:** Use exact decimal money values, never `float` or `double`; round to two decimal places using half-up rounding. The requirements specify mobile top-up fee examples of 33.33 EGP -> 1.00 EGP and 100.37 EGP -> 1.51 EGP.

**Implemented mechanisms:** Existing biller request contracts use `decimal` for amounts. The CI workflow includes a static guard against `float` or `double` variable declarations in API C# source.

**Current status:** The available code uses `decimal` for biller amounts. The fee calculation and rounding acceptance tests cannot be demonstrated because the Fees module and its business rules are not present in this snapshot.

## Summary of verification boundaries

| Requirement | Current evidence | Remaining work |
|---|---|---|
| NFR-01 | Callback duplicate/conflict tests only | Wallet/payment idempotency and concurrent balance tests |
| NFR-02 | Mock billers exist | Complete payment endpoint and 100 RPS/60-second load run |
| NFR-03 | Adapter isolation test passed in local Release suite (38/38 tests passed) | Confirm latest GitHub Actions result |
| NFR-04 | Factory extensibility/registration tests | Preserve a dedicated new-biller Git diff as evidence |
| NFR-05 | No ledger/audit implementation | Integrate with Part B ledger and audit every movement |
| NFR-06 | Coverlet + CI artifact; previous API coverage measurement | Re-run CI; measure actual domain layer when available |
| NFR-07 | `decimal` biller amount and CI static guard | Fee module and required rounding unit tests |
