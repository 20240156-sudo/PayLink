# Pattern note: Strategy (fee calculation)

Fill every `TODO(team)` yourselves — the brief grades your critique of the AI output, so it must be your real prompt, the real answer and your real judgement (copy them from `docs/prompt-log.md`).

## Problem
Fees differ per service: fixed 2.50 EGP (electricity, water), 1.5% with a 1 EGP minimum (mobile top-up), tiered 2/4 EGP (internet), and 0 during a promotion. One `if/else` chain in the payment code would change every time a fee rule changes.

## Code before
TODO(team): paste the version you had before refactoring (or the snippet you gave the AI).

## AI refactoring prompt and answer
TODO(team): paste the prompt (role, context, constraints, output format) and summarise the answer.

## Critique of the AI answer
TODO(team): what was wrong, unnecessary or risky (for example floating point instead of `decimal`, rules hard-coded instead of configuration, a strategy class per biller).

## Final code
`PayLink.Wallet/Application/Fees.cs`: `IFeeStrategy`; `FlatFeeStrategy`, `PercentageFeeStrategy` (`decimal`, `MidpointRounding.AwayFromZero`, min/max clamp), `TieredFeeStrategy`; context `FeeEngine` (promotion first, then category strategy, then default); `FeeEngineFactory` builds it from configuration.
Tests: `PayLink.Wallet.Tests/FeeTests.cs`.
