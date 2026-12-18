# Payment Flow and Lifecycle (Person A)

## Orchestration order (`PaymentOrchestrator.CreatePaymentAsync`)

1. **Validate request** (`CreatePaymentRequestValidator`): checks required fields, `ServiceId`, `CustomerContact`, positive `decimal` amount, 3-letter currency, non-null `BillerParameters`.
2. **Acquire idempotency key** (`IdempotencyService` + `IIdempotencyStore`):
   - Unique key (max 128 chars) + SHA-256 `RequestFingerprint`.
   - Same key + same payload (completed) → returns original stored response with `IsReplay = true`.
   - Same key + same payload (in progress) → returns `PAYMENT_IN_PROGRESS` (`409 Conflict`).
   - Same key + different payload → returns `IDEMPOTENCY_CONFLICT` (`409 Conflict`).
   - PostgreSQL persistence (`EfIdempotencyStore`) enforces uniqueness via the primary key `payment_core_idempotency.Key` and atomic insert.
3. **Fraud check** (`IPaymentFraudChecker.EvaluateAsync` → Person B): rejected requests abandon the idempotency key and never create a payment or hold funds.
4. **Fee calculation & catalog/adapter preflight** (`IPaymentFeeCalculator.CalculateAsync` → Person B + `BillerAdapterFactory`): validates active service, matching biller code, registered adapter, amount bounds, and non-negative fee with `TotalAmount == Amount + FeeAmount` (`decimal`). Failures abandon the idempotency key before holding funds.
5. **Create and persist payment** (`IPaymentRepository.AddAsync`): saves `Payment` in `Initiated` plus initial `payment_core_status_history` entry (`null → Initiated`) atomically.
6. **Hold wallet funds** (`IWalletPaymentGateway.HoldFundsAsync` → Person B):
   - Failure (e.g., `INSUFFICIENT_FUNDS`) → `Initiated → Rejected`, releases fraud daily-limit reservation, persists atomically, completes idempotency (`422`).
   - Exception (ambiguous remote outcome) → stays `Initiated` (since Brief §2.5 has no `Initiated → Unknown`), completes idempotency with `WALLET_HOLD_UNKNOWN` (`202 Accepted`) for reconciliation.
   - Success → `Initiated → FundsHeld`, persists atomically before contacting any biller.
7. **Send payment to biller** (`IBillerGateway.PayAsync` → Person C):
   - Transitions `FundsHeld → SentToBiller` and persists **before** the outbound biller call.
   - No biller-specific protocol logic exists in `PaymentOrchestrator` (Hard Case 8).
8. **Handle biller outcome**:
   - **Completed**: settles wallet hold (`SettleFundsAsync`). If confirmed → `SentToBiller → Completed`. If settlement fails/throws → `SentToBiller → Unknown` (`SETTLEMENT_UNKNOWN`, funds stay held).
   - **Refused (Hard Case 3)**: transitions `SentToBiller → Failed` (preserving refusal reason in history), releases fraud daily-limit reservation, calls `ReleaseFundsAsync` once. If confirmed → `Failed → Refunded` (`BILLER_REFUSED`, `422`). If release fails/throws → stays `Failed` (`RELEASE_UNKNOWN`, `422`; never falsely claims `Refunded`).
   - **Pending / Timeout / Exception**: transitions `SentToBiller → Unknown` (`BILLER_UNKNOWN`, `202 Accepted`), keeping funds held with no automatic refund.
9. **Complete idempotency record**: persists the final status code and JSON body atomically.
10. **Publish event** (`IPaymentEventPublisher.PublishAsync` → Person D): published only for `Completed`, `Failed`, or `Refunded`; notification failures never alter the payment outcome.

## Asynchronous callbacks and re-query (`PaymentCoreBillerOutcomeSink` & `PaymentCorePaymentLookup`)

- Registered in `Program.cs` **before** `AddBillers` so Person C's `TopUpNetCallbackHandler` and `RequeryBillerCommand` use real Payment Core persistence instead of `DevPlaceholders`.
- `IPaymentLookup.ExistsAsync` checks `IPaymentRepository.GetByReferenceAsync` (supports `PaymentId` in `N`/`D` format and `BillerReference`).
- `IBillerOutcomeSink.OnFinalResultAsync` guards terminal states (`Completed`, `Rejected`, `Refunded`) so duplicate callbacks never settle or release twice, records actor `BILLER_CALLBACK` in status history, and keeps `Failed` payments in `Failed` if release fails.

## FR-20: Support payment search and full history

- Endpoint: `GET /api/admin/payments?reference={reference}`
- Authorization: `X-Admin-Key` header via shared `AdminKeyAuthorization.Check` (`401` missing, `403` invalid/unconfigured).
- Lookup: matches `PaymentId` (`N` 32-char hex or `D` hyphenated GUID) or exact `BillerReference`.
- Response (`PaymentHistoryResponse`): payment summary (no `CustomerContact` or secrets) plus complete chronological `History` ordered by `(ChangedAt, Id)`.
- Persistence: PostgreSQL table `payment_core_status_history` with FK (`DeleteBehavior.Restrict`) to `payment_core_payment` and index `(PaymentId, ChangedAt, Id)`. Non-status updates never create duplicate history entries.

## Hard Cases 3 and 8

- **Hard Case 3 (Biller refusal after hold):** Verified by `HardCase3_BillerRefusal_ShouldReleaseOnce_PreserveReason_RecordHistory_AndReplaySafely`, `BillerRefused_ReleaseFailed_ShouldStayFailed_WithoutClaimingRefunded`, and `BillerOutcomeSink_UnknownPayment_RefusedThenDuplicateCallback_ReleasesOnce`.
- **Hard Case 8 (Adding a new biller):** Verified by `HardCase8_NewBiller_WorksThroughIBillerGatewayWithoutOrchestratorChanges` and `HardCase8_PaymentCoreBillerAdapter_SupportsNewlyRegisteredBillerAdapter` (custom `GASCO` biller runs without modifying `PaymentOrchestrator`).
