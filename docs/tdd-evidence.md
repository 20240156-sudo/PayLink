# TDD evidence (red → green → refactor)

Taken from the git history (`git log --reverse`). Before submitting, run `git checkout <red-sha>` and `dotnet test` once per feature to confirm the new tests fail, then do the same for the green SHA, and paste the outputs into the final report.

| # | Feature | Red (failing test first) | Green (implementation) | Refactor / cleanup |
|---|---|---|---|---|
| 1 | ElectroCo adapter returns Timeout when the biller is silent (hard case 2) | `e8f5408` 2026-12-15 "Test: ElectroCo timeout (red)" | `6d64e72` 2026-12-15 "ElectroCo returns Timeout (green)" | `7828206` 2026-12-15 "Refactor: shared timeout helper" |
| 2 | Customer registration with hashed password | `b2c5da1` 2026-12-15 "test: failing tests for customer registration" | `f6d7b8d` 2026-12-15 "feat: customer registration with hashed password" | add the cleanup commit SHA if there is one |
| 3 | Login with roles and blocked accounts | `24f5b2f` 2026-12-16 "test: failing tests for login" | `e4b7bd1` 2026-12-16 "feat: login with roles and blocked accounts" | add the cleanup commit SHA if there is one |

Tests: `PayLink.Tests/Billers/ElectroCoAdapterTimeoutTests.cs`, `PayLink.Wallet.Tests/RegistrationTests.cs`, `PayLink.Wallet.Tests/LoginTests.cs`.
