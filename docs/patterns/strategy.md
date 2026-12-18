# Pattern note: Strategy (fee calculation)

## Problem
Fees differ per service: fixed 2.50 EGP (electricity, water), 1.5% with a 1 EGP minimum (mobile top-up), tiered 2/4 EGP with the limit at 200 EGP (internet), and 0 during a promotion. One `if/else` chain in the payment code would change every time a fee rule changes.

## Code before (illustrative: it shows the problem the pattern solves)
```csharp
public decimal CalculateFee(string category, decimal amount, bool promotionActive)
{
    if (promotionActive) return 0m;
    if (category == "Electricity" || category == "Water") return 2.50m;
    if (category == "MobileTopUp") return Math.Max(Math.Round(amount * 0.015m, 2), 1m);
    if (category == "Internet") return amount <= 200m ? 2m : 4m;
    return 0m;
}
```
Every new rule edits this one method, and every rule is tested through it.

## AI refactoring prompt and answer
Tool: Claude (Sonnet 5.5), 18 December 2026. The Strategy was already implemented, so the AI was asked to review the final code in `Fees.cs`, not to write it.

**Prompt (summarized: the student asked for this note and pasted the code, and the review itself was written by Claude)**
> Write the Strategy pattern note for our fee code, with the AI prompt and answer and a critique. Here is `Fees.cs`.

**Answer (summary)**
Claude found that the structure is right (one small class per rule, a factory that builds them from configuration, an engine that checks promotions first), and listed six findings:
1. The rules are read from `appsettings.json`, so changing a fee needs a restart or a redeploy.
2. `PaymentFeeCalculator` uses `service?.Category ?? ""`, so a service id that is not in the catalog gets the default fee instead of an error.
3. An empty tier list fails on `_tiers[^1]`.
4. `FeeEngine.Calculate` does not check that the amount is positive.
5. `Math.Clamp` throws if the minimum is greater than the maximum.
6. A promotion is active on both its start and its end instant.

## Critique of the AI answer
- **Wrong:** the first version of the answer said the fee calculator used by Payment Core returns no error for an unknown service. That was not checked: Payment Core has its own adapter. The sentence was corrected to say only what the code shows (`PaymentFeeCalculator` does not return an error).
- **Wrong:** the first version of this note listed two API test names that do not exist on `main`. They were replaced by the real tests in `FeeTests.cs` after searching the repository.
- **Wrong:** the first version also wrote a prompt as if the student had sent it. It was replaced by an honest summary of what was asked.
- **Unnecessary:** findings 3, 4 and 5 are about bad configuration or bad input that the current configuration and the endpoint already prevent, and finding 6 is only a wording point. They were left out of the note, to keep only what matters for the brief and the payment flow.
- **Kept:** finding 1 (FR-24 asks for fee changes without a redeploy) and finding 2 (an unknown service id).
- Rounding is half-up to 2 places and `decimal` is used everywhere, so the answer did not suggest floating point.

## Final code
`PayLink.Wallet/Application/Fees.cs`: `IFeeStrategy`; `FlatFeeStrategy`; `PercentageFeeStrategy` (`decimal`, `MidpointRounding.AwayFromZero`, min/max clamp); `TieredFeeStrategy`; context `FeeEngine` (promotion first, then category strategy, then default); `FeeEngineFactory` builds it from configuration; `PaymentFeeCalculator` looks up the service category.

Tests: `PayLink.Wallet.Tests/FeeTests.cs`: `Flat_ReturnsSameFeeForAnyAmount`, `Percentage_MobileTopUpRule`, `Percentage_AboveMaximum_UsesMaximum`, `Tiered_InternetRule`, `Engine_FromConfig_FollowsTheBriefExamples`, `Engine_ReportsWhichRuleWasApplied`, `Engine_UnknownCategory_UsesDefaultRule`, `Promotion_InsideDates_FeeIsZero`, `Promotion_OutsideDates_NormalFeeApplies`, `Promotion_OtherBiller_DoesNotApply`, `Calculator_LooksUpCategoryFromCatalog`.

```csharp
var strategy = _byCategory.TryGetValue(category, out var found) ? found : _default;
return new FeeResult(strategy.Calculate(request.BillAmount), strategy.Name);
```

## Known limitations
- Fee rules and promotions are loaded from `appsettings.json` at start, so a change needs a restart. FR-24 (change fees and limits without redeploying) is not met by this code.
- `PaymentFeeCalculator` charges the default fee for a service id that is not in the catalog instead of failing.

Drafted with Claude; reviewed and checked against the repository by Sama Khaled.
