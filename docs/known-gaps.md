# Known gaps against the brief (be upfront about these in the report)

| Item | Status | What to do |
|---|---|---|
| FR-20 (Must) support searches a payment by reference and sees full history | Only `GET /api/payments/{id}` exists | Add `GET /api/admin/payments?reference=` returning the payment and its state history |
| FR-21 (Should) block / unblock an account | Blocking is checked at login and by fraud rules; no unblock endpoint found | Add admin block/unblock endpoints with audit log entries |
| FR-24 (Should) edit fees and limits without redeploy | `system_config` table exists; no admin endpoint | Add admin read/update endpoints for it |
| FR-27, FR-28 (Could) refund of a completed payment, admin daily totals | Not found in the API | Implement, or state as not done |
| State machine | Code allows `Initiated→Unknown`, `Failed→Unknown`, `Unknown→Refunded`, which brief 2.5 does not list | See `docs/patterns/state.md` |
| Performance NFR | No measured result | Run `tests/load/payments.k6.js`, fill `docs/performance-test.md` |
| Notification publishing | RabbitMQ publish without a transactional outbox; an event can be lost if the broker is down at publish time | Documented limitation; mention in the report |
| `AcceptAllPaymentLookup` in `PayLink.API/Billers/DevPlaceholders.cs` | Always returns true | Confirm it is not registered in the production flow |
| NetCo batch biller | Optional in the brief | Not required |
