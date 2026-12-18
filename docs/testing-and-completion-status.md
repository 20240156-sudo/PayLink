# PayLink Phase 2 — Testing and Completion Status

**Status date:** 18 December 2026  
**Purpose:** Record the latest test execution evidence without overstating what has been verified.

## 1. Latest automated test run

Command:

```bash
dotnet test PayLink.slnx --configuration Release --collect:"XPlat Code Coverage" --settings PayLink.Tests\coverlet.runsettings
```

Result reported by the local test runner:

| Metric | Result |
|---|---:|
| Total tests | 294 |
| Passed | 280 |
| Failed | 0 |
| Skipped | 14 |
| Duration | 13.4 seconds |
| Build | Succeeded |

The 14 skipped tests were database integration tests in `PayLink.Wallet.Tests`. Their skip message requires `ConnectionStrings__Default` to be set. Therefore, this run does **not** establish that those database integration scenarios passed.

## 2. Coverage result

Coverage was collected for two test projects:

| Test project | Lines covered | Valid lines | Line coverage |
|---|---:|---:|---:|
| `PayLink.Tests` | 1,145 | 4,674 | 24.50% |
| `PayLink.Wallet.Tests` | 318 | 3,332 | 9.54% |
| Combined (weighted by valid lines) | 1,463 | 8,006 | 18.27% |

Calculation:

`(1,145 + 318) / (4,674 + 3,332) × 100 = 18.27%`

**Assessment:** The measured combined line coverage is below a 70% target. Do not claim that the coverage requirement has been met based on this run. Confirm the assignment's exact coverage scope (whole solution, selected projects, or domain/business logic) before comparing the result to the threshold.

Coverage reports were generated at:

- `PayLink.Tests/TestResults/49e4e22e-91a9-49f9-808a-c61f2085040d/coverage.cobertura.xml`
- `PayLink.Wallet.Tests/TestResults/efd14d97-906d-41ee-9be5-69905acd7e6e/coverage.cobertura.xml`

These run-specific folders may change on the next test run. Use the newest reports when updating the result.

## 3. Hard-case test evidence

The reviewed test suite includes the following high-risk scenarios:

| Scenario | Test |
|---|---|
| Biller timeout leaves payment in an uncertain state while funds remain held | `BillerTimeout_ShouldKeepFundsHeld_AndBecomeUnknown` |
| Failure to release funds after biller refusal | `BillerRefused_ReleaseFailed_ShouldRemainFailed` |
| Settlement failure after biller completion | `BillerCompleted_SettlementFailed_ShouldBecomeUnknown` |
| Biller throws an exception | `BillerThrows_ShouldBecomeUnknown_WithoutReleasingFunds` |
| Repeated idempotency key returns the original payment without a duplicate biller call | `SameIdempotencyKey_ShouldReturnOriginalPayment_WithoutDuplicateBillerCall` |
| Reusing an idempotency key with a different request returns a conflict | `SameIdempotencyKey_DifferentRequest_ShouldReturnConflict` |
| Concurrent identical callbacks are processed exactly once | `ConcurrentIdenticalCallbacks_ProcessExactlyOnce` |
| Concurrent daily-limit reservations do not exceed the limit | `DailyLimit_ConcurrentReservations_NeverExceedTheLimit` |

These are test-suite evidence for the listed scenarios. Keep the exact test names aligned with the current repository if tests are renamed.

## 4. TDD evidence

**Status: not yet verified.**

The presence of tests does not by itself prove Test-Driven Development. To claim TDD for three features, provide chronological evidence that the tests were committed before the corresponding implementation (for example, Git commit history showing a failing test first and a later implementation making it pass), or contemporaneous development records accepted by the course.

Until that evidence is collected, describe TDD as unverified rather than claiming it was completed.

## 5. Actions required before final submission

1. Confirm the assignment's precise definition and scope for the 70% coverage threshold.
2. Run the 14 skipped database integration tests against the intended test database, then record the actual pass/fail/skip counts.
3. Inspect the latest Cobertura reports to identify low-coverage business-logic classes and add focused tests where they provide meaningful risk coverage.
4. Collect Git-history or development-log evidence for at least three TDD features, if required by the rubric.
5. Re-run the full test and coverage command after changes and replace the figures in this document with the newest results.

## 6. Current honest completion assessment

| Requirement | Current evidence | Status |
|---|---|---|
| Automated tests execute | 280 passed, 0 failed | Verified for this run |
| Database integration tests | 14 skipped because connection string was not set | Not verified in this run |
| Eight hard cases | Eight named scenarios identified in the test suite | Evidence identified; retain test output as proof |
| Coverage threshold | Combined line coverage 18.27% | Not met if threshold applies to the combined measured scope |
| TDD for three features | Chronological test-first evidence not yet collected | Unverified |

Do not present the overall testing requirements as fully complete until the outstanding items above have been addressed.
