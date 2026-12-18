# Known gaps against the brief (state these in the report)

| Item | Status | What to do |
|---|---|---|
| FR-8 (Must) bill inquiry: customer sees the amount, fee and total before paying | Not implemented. The catalog has `SupportsInquiry`; no adapter or endpoint asks the biller | Implement `InquireAsync` for ElectroCo and AquaCo plus an endpoint, or declare it not done |
| FR-13 (Must) Unknown payments re-queried at 1, 5 and 15 minutes | `UnknownPaymentRetryRunner` and `RequeryBillerCommand` exist and have tests, but nothing in the payment flow starts them | Connect them with a background service, or declare it not connected |
| FR-20 (Must) support searches a payment by reference | Implemented (`GET /api/admin/payments?reference=`, `X-Admin-Key`) | Apply migration `20261218172529_AddPaymentStatusHistory`; configure the admin key in Docker |
| Admin key in Docker | `Admin:ApiKey` is read by the guard, but compose and `.env.example` do not set it, so admin endpoints answer 403 | Add `ADMIN_API_KEY` to `.env.example` and `Admin__ApiKey` to the `api` service |
| FR-21 (Should) block and unblock | Blocking works at login and in fraud rules; no unblock endpoint | Add admin endpoints with audit entries, or declare |
| FR-24 (Should) edit fees and limits without redeploy | `system_config` table exists; no admin endpoint | Add read and update endpoints, or declare |
| FR-27, FR-28 (Could) refund of a completed payment, admin daily totals | Not found in the API | Implement or declare |
| Internet bills | Catalog assigns internet services to NetCo, which has no adapter or mock | Declare NetCo not built, or change the catalog |
| State machine | Matches brief 2.5 (`Initiated` to `Unknown`, `Failed` to `Unknown` and `Unknown` to `Refunded` removed). A failed wallet hold stays `Initiated` with `WALLET_HOLD_UNKNOWN` | See `docs/patterns/state.md` |
| TopUpNet "accepted" | Part A maps accepted, timeout and exceptions to `Unknown`; Phase 1 decision A-07 kept it in `SentToBiller` | Record the final decision in the report |
| Performance NFR | No measured result | Run `tests/load/payments.k6.js`, fill `docs/performance-test.md` |
| Coverage | No CI-confirmed domain-logic number in the documents | Take the number from the latest CI run and use it everywhere |
| Notification publishing | RabbitMQ publish without a transactional outbox; an event can be lost if the broker is down | Documented limitation |
| Notification providers | SMS and push endpoints are empty in configuration | State that real delivery is not verified |
| `AcceptAllPaymentLookup` in `DevPlaceholders.cs` | Overridden in `Program.cs` before `AddBillers` by `PaymentCorePaymentLookup` and `PaymentCoreBillerOutcomeSink` | Keep as a placeholder for isolated tests only |
| Hard case 3 | Adapter test and orchestrator test exist; no single test checks the customer message contains the reason | Add one orchestrator-level test, link it in the matrix |
| Stale documents | `quality-attributes-analysis.md`, `part-d-completion-status.md`, `testing-and-completion-status.md`, `design-patterns-catalogue.md` (Observer gap), `README.md` (90.61%) | Update to match the final code and the latest CI run |
| NetCo batch biller | Optional in the brief | Not required |
