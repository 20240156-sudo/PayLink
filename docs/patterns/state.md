# Pattern note: State (payment life cycle)

Fill every `TODO(team)` yourselves (real prompt, real answer, real critique).

## Problem
A payment may only move along the transitions in brief section 2.5. Scattered `if (status == ...)` checks let illegal transitions slip in.

## Code before
TODO(team).

## AI refactoring prompt and answer
TODO(team).

## Critique of the AI answer
TODO(team).

## Final code
`PayLink.API/PaymentCore/Domain/PaymentStates.cs` (`IPaymentState` + one class per state), held by `Payment.cs`. Tests: `PayLink.Tests/PaymentCore/Domain/PaymentTests.cs`.

## Deviation from the brief that you must decide on before the discussion
The code allows three transitions that the table in brief 2.5 does not list: `Initiated → Unknown`, `Failed → Unknown`, and `Unknown → Refunded` (test `Unknown_Should_Allow_Refunded_When_Release_Is_Confirmed`). FR-11 says "no other transitions", and the brief says an `Unknown` payment is never refunded automatically. Either remove these transitions (and update the tests), or document them as a deliberate decision with the reason in an ADR or in this note.
