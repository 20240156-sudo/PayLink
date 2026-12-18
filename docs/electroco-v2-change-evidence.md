# ElectroCo API v2 - change isolation evidence

Source: `git show --name-only` on the three v2 commits (author: Aseel).

| Commit | Date | Message |
|---|---|---|
| 9a5c737 | 2026-12-16 | feat: migrate ElectroCo adapter to v2 |
| eb4787f | 2026-12-16 | style: fix ElectroCo formatting |
| ea07be7 | 2026-12-17 | Handle invalid ElectroCo v2 signatures |

## Files changed (unique, all three commits)

| File | Why it changed |
|---|---|
| PayLink.API/Billers/ElectroCoAdapter.cs | v2 endpoints (`v2/payments`), piaster conversion, HMAC-SHA256 `X-Signature`, 401 invalid-signature handling |
| PayLink.API/Billers/ElectroCoModule.cs | v2 wiring/options for the ElectroCo integration |
| PayLink.API/appsettings.json | ElectroCo v2 configuration (base URL, signing settings) |
| PayLink.MockBillers/ElectroCoMock.cs | Mock server follows the v2 contract |
| PayLink.Tests/Billers/ElectroCoAdapterTests.cs | v2 contract tests (fields, piasters, signature) |
| PayLink.Tests/Billers/ElectroCoAdapterTimeoutTests.cs | Adjusted for v2 |
| PayLink.Tests/Billers/BillerFactoryTests.cs | 1-line test adjustment (test file only) |

## Not changed by the v2 migration
PaymentCore (orchestrator, domain, idempotency), PayLink.Wallet (fees, fraud, ledger), Notifications, Reconciliation, and the AquaCo / TopUpNet adapters.

Production changes are limited to the ElectroCo integration files plus configuration; the only other touched file is a test.

## Re-check before submitting
`git show --name-only 9a5c737 eb4787f ea07be7 | sort -u`
