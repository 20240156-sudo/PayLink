# Part B: Wallet, fees and fraud (report section, about 3 pages)

Owner: Sama Khaled. Facts below come from the repository code and tests. Fill every `[ ]` with your own results.

## 1. What Part B delivers

| Area | What exists | Where |
|---|---|---|
| Accounts | Customer registration (hashed password), login with roles and blocked-account check, upgrade of a customer to Verified (FR-2, admin only, audited) | `PayLink.Wallet/Application/Registration.cs`, `Login.cs`, `CustomerUpgrade.cs` |
| Wallet and ledger | Available and held balances computed from ledger entries; top-up; hold, release and settle; platform wallet for fee income; agent commission | `PayLink.Wallet/Domain/`, `Application/WalletService.cs`, `Infrastructure/` |
| Biller catalog | Billers, services, required fields, min and max amounts, enable and disable (admin) | `PayLink.Wallet/Infrastructure/CatalogEntities.cs`, `PayLink.API/WalletApi/CatalogAdminEndpoints.cs` |
| Fees and commissions | Fixed, percentage, tiered and promotion fees from configuration; commission is 40% of the fee | `PayLink.Wallet/Application/Fees.cs`, `appsettings.json` (`Fees`) |
| Fraud checks | A chain of rules: amount range, blocked account, velocity, daily limit | `PayLink.Wallet/Application/Fraud.cs` |
| Audit log | Admin actions such as catalog changes and the customer upgrade are written to `audit_log` (`[confirm whether every money movement is audited, target NFR-05]`) | `PayLink.Wallet/Infrastructure/AuditLog.cs` |
| Database | EF Core migrations in `PayLink.Wallet/Infrastructure/Migrations/` (7 migrations) | see section 5 |

## 2. Money rules

- A balance is never stored. It is the sum of ledger entries (FR-5).
- Hold, release and settle each take an operation id. Calling the same operation twice changes the money only once. Tests: `Hold_SameOperationIdTwice_HoldsOnlyOnce`, `Release_Twice_ReleasesOnlyOnce`, `Settle_Twice_SettlesOnlyOnce`, `Release_AfterSettle_DoesNothing`, `Settle_AfterRelease_DoesNothing`.
- A hold above the available balance is rejected, so the balance never goes negative: `Hold_MoreThanAvailable_IsRejected`.
- Money uses `decimal`. The pipeline fails the build if `float` or `double` is declared in `PayLink.API` (the check does not scan `PayLink.Wallet`): `[run the same search on PayLink.Wallet and report the result]`.

## 3. Fees (Strategy) and commission

Configuration (`appsettings.json`, section `Fees`): Electricity and Water flat 2.50 EGP; MobileTopUp 1.5% with a 1 EGP minimum; Internet tiered, 2 EGP up to 200 and 4 EGP above; default flat 2.50; promotions list currently empty.

`FeeEngine` chooses the promotion first, then the strategy for the service category, then the default. `FeeEngineFactory` builds it from configuration. Tests: `PayLink.Wallet.Tests/FeeTests.cs`. Percentage fees round half away from zero.

Commission: 40% of the fee, credited to the agent's available balance, rounded to two decimals, once per payment. Tests: `Commission_Is40PercentOfFee_CreditedToAvailable`, `Commission_IsRoundedToTwoDecimals`, `Commission_ZeroFee_CreditsNothing`, `Commission_SamePaymentTwice_CreditedOnlyOnce`.

## 4. Fraud checks (Chain of Responsibility)

The chain is built as range, then blocked account, then velocity, then daily limit. Each handler either rejects with a reason or passes the request on.

| Rule | Behaviour proved by a test |
|---|---|
| Amount range | below minimum, above maximum, exact boundaries allowed, a service's own limit wins when stricter |
| Blocked account | blocked rejected; temporary block rejected while active and allowed after it expires |
| Velocity | the sixth attempt in a minute blocks the account; allowed again after ten minutes; slow attempts never block; a replay of the same reference is not counted |
| Daily limit | Basic stops above 5,000; Verified stops above 30,000; releasing a reservation frees the amount; the same reference reserves once; the day changes at Cairo midnight; concurrent reservations never exceed the limit |

Tests: `PayLink.Wallet.Tests/FraudTests.cs`.

## 5. Database

The code defines at least 16 tables (found by `ToTable(...)`): `agent`, `audit_log`, `biller`, `biller_service`, `commission_adjustment`, `customer`, `ledger_entry`, `refund`, `staff_user`, `system_config`, `wallet`, `notification_delivery`, `payment_core_idempotency`, `payment_core_payment`, `payment_core_status_history`, `reconciliation_report` (the last five belong to Parts A and D). Wallet migrations: InitialWallet, AddAccounts, AddPaymentReference, AddCatalogAndAudit, UseNetCoForInternet, AddPlatformWallet, AddRefundCommissionAdjustmentSystemConfig. The brief asks for 10 or more tables. `[list the final table count from the database, e.g. \dt in psql]`

## 6. Hard cases

- **Case 1 (same payment twice):** handled in Part A's idempotency; Part B's hold is also idempotent by operation id.
- **Case 4 (two payments at once, balance covers one):** `ConcurrentHolds_NeverSpendMoreThanTheBalance` in `EfWalletGatewayTests.cs`. It needs PostgreSQL and is skipped without `ConnectionStrings__Default`: `[confirm it ran in CI]`.

## 7. Endpoints (OpenAPI)

Registration and login (`/api/auth/...`), wallet top-up, balance and history (`/api/wallet/{customerId}/...`), catalog reading (`/api/catalog/...`), catalog administration (`/api/admin/catalog/...`), customer upgrade (`/api/admin/customers/{customerId}/upgrade`). Administration uses the `X-Admin-Key` header.

## 8. Tests and TDD evidence

- Wallet test project: `PayLink.Wallet.Tests` (`[number]` tests, coverage of Domain and Application code `[ %, from the latest CI run]`).
- TDD: registration (`b2c5da1` red, `f6d7b8d` green) and login (`24f5b2f` red, `e4b7bd1` green). `[add the cleanup commit SHA if there is one]`

## 9. Gaps to state honestly

- FR-21 (unblock account) and FR-24 (edit fees and limits without redeploying) are not available through the API. The `system_config` table exists.
- FR-27 (refund of a completed payment) and FR-28 (admin totals) are not built.
- Internet services are catalogued under NetCo, which has no adapter.
- The upgrade, catalog and audit endpoints use a shared admin key, not role-based login.

## 10. AI use

3 prompt-log entries (at least one rejected or fixed) and 3 lines of lessons: `docs/prompt-log.md`, `docs/ai-lessons-part-b.md`.
