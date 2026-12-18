# Pattern note: State (Payment Life Cycle)

> Fill every `TODO(team)` yourselves using our real development history (real prompt, real answer, real critique). Do not fabricate historical AI conversations or pre-refactoring code.

## Problem

A payment may only move along the transitions permitted by the Student Brief §2.5 (FR-11). Scattered `if (status == ...)` checks let illegal transitions slip in and make terminal states hard to protect.

## Code before

TODO(team): Paste or summarize the original pre-refactoring implementation (if any) from our real history.

## AI refactoring prompt and answer

TODO(team): Paste the real prompt used to design/refactor the State pattern and a concise summary of the AI's answer.

## Critique of the AI answer

TODO(team): Record what our team accepted, fixed, or rejected from the AI's State pattern suggestion and why.

## Final code

- State interface and concrete states: `PayLink.API/PaymentCore/Domain/PaymentStates.cs` (`IPaymentState`, `InitiatedState`, `FundsHeldState`, `SentToBillerState`, `UnknownState`, `FailedState`, `CompletedState`, `RejectedState`, `RefundedState`).
- Context entity: `PayLink.API/PaymentCore/Domain/Payment.cs` (`Payment.TransitionTo(PaymentStatus)` delegates to `_state.TransitionTo(newStatus)`).
- Status enum: `PayLink.API/PaymentCore/Domain/PaymentStatus.cs`.
- History record: `PayLink.API/PaymentCore/Domain/PaymentHistoryEntry.cs`.
- Tests: `PayLink.Tests/PaymentCore/Domain/PaymentTests.cs` (covers every allowed transition, every disallowed transition, and all 3 terminal states against all 8 statuses).

## Allowed transitions (strictly matching Brief §2.5 / FR-11)

| From | Allowed To |
|---|---|
| `Initiated` | `FundsHeld`, `Rejected` |
| `FundsHeld` | `SentToBiller` |
| `SentToBiller` | `Completed`, `Failed`, `Unknown` |
| `Unknown` | `Completed`, `Failed` |
| `Failed` | `Refunded` |
| `Completed` | *(terminal — none)* |
| `Rejected` | *(terminal — none)* |
| `Refunded` | *(terminal — none)* |

## Resolution of previous deviations

Three transitions that previously existed in `PaymentStates.cs` were **not** listed in Brief §2.5 and have been **removed**:

1. `Initiated → Unknown` — removed.
2. `Failed → Unknown` — removed. When a biller refuses a payment and wallet release cannot be confirmed, the payment now stays in `Failed` with error code `RELEASE_UNKNOWN` (matching `PAYMENT_CORE_DESIGN.md`), instead of transitioning to `Unknown` or falsely claiming `Refunded`.
3. `Unknown → Refunded` — removed. An `Unknown` payment must never trigger an automatic refund and may only move to `Completed` or `Failed` after confirmation (then `Failed → Refunded` once wallet release is confirmed).

## Genuine ambiguity requiring team/instructor awareness

When `IWalletPaymentGateway.HoldFundsAsync` throws an exception before the payment reaches `FundsHeld`, the hold *may* have succeeded remotely, yet Brief §2.5 does not define an `Initiated → Unknown` transition. The orchestrator currently keeps the payment in `Initiated` (never falsely marking it `Rejected`), persists an audit note (`WALLET_HOLD_UNKNOWN`), and returns HTTP `202 Accepted` so operations can reconcile it. If the team/instructor prefers an explicit `Initiated → Unknown` transition in the brief, it should be approved formally in an ADR before re-enabling it.
