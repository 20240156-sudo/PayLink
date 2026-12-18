# Pattern note: Chain of Responsibility (fraud checks)

> Facts below come from the code. Fill every `TODO(team)` yourselves with your real history: a real prompt, a real answer and your real critique. Do not invent them.

## Problem
Before money is held, a payment has to pass several independent rules: allowed amount, account not blocked, not too many attempts in a minute, and the daily limit. One method with a long list of `if` statements would mix all the rules, and every new rule would change that method.

## Code before
TODO(team): paste the version you had before the refactoring, or the snippet you gave the AI.

## AI refactoring prompt and answer
TODO(team): paste the prompt (role, context, constraints, output format) and summarise the answer.

## Critique of the AI answer
TODO(team): what was wrong, unnecessary or risky. Check, for example: did it use `double` for money; did it hard-code limits instead of reading configuration; did it forget that a replay of the same payment must not count twice; did it handle two payments arriving at once?

## Final code
`PayLink.Wallet/Application/Fraud.cs`:
- `FraudHandler`: abstract base class holding the next handler; `SetNext(...)` returns the next handler so calls can be chained.
- Concrete handlers: `AmountRangeHandler`, `BlockedAccountHandler`, `VelocityHandler`, `DailyLimitHandler`.
- The chain is built in this order: range, blocked account, velocity, daily limit. A handler either rejects with a reason or passes the request on.

Behaviour (daily limit 5,000 for Basic and 30,000 for Verified, block after more than five attempts in 60 seconds for ten minutes, Cairo time for the day) comes from configuration and is described in `docs/part-b-wallet-fees-fraud-report.md`.

## Tests
`PayLink.Wallet.Tests/FraudTests.cs`, for example `Range_ExactBoundaries_AreAllowed`, `Velocity_SixthAttemptInAMinute_BlocksTheAccount`, `Velocity_ReplayOfTheSameReference_IsNotCounted`, `DailyLimit_ConcurrentReservations_NeverExceedTheLimit`.

## Folder mapping
Chain of Responsibility: `PayLink.Wallet/Application/Fraud.cs`.
