# Person A Evidence Summary — Habiba Abohamda

> **Honesty note:** Nothing in this file is fabricated. Items requiring real team history, personal reflections, or real prior AI conversations are explicitly marked `TODO(team)`.

## 1. Automated Test Results (Dockerized `mcr.microsoft.com/dotnet/sdk:10.0`)

On Windows host, execution of newly compiled unsigned test DLLs is blocked by Windows Application Control policy (`System.IO.FileLoadException`, `0x800711C7`). All builds succeeded on the host (`0 Warning(s), 0 Error(s)`), and `PayLink.Tests` was executed in Linux `mcr.microsoft.com/dotnet/sdk:10.0` with XPlat Code Coverage (`PayLink.Tests/coverlet.runsettings`):

- **Result:** `286 passed, 2 failed, 0 skipped, 288 total` (`646 ms`).
- **All PaymentCore tests:** passed (domain lifecycle, invalid transitions, terminal states, orchestration order, Hard Case 3, Hard Case 8, idempotency, concurrency, FR-20 search & auth, repository history, callback sink idempotency, EF Core model metadata).
- **2 failures (out of Person A scope):** `PayLink.Tests.Messaging.QueueConsumerIntegrationTests` (Person D) failed because `PAYLINK_TEST_RABBITMQ_PASSWORD` was not set (no live RabbitMQ broker in that isolated test container).

## 2. PaymentCore Line Coverage (measured from `coverage.cobertura.xml`)

Source: `PayLink.Tests/TestResults/87617d20-8003-4bd1-aeb5-bc4e1a15c380/coverage.cobertura.xml`
Excluded by `PayLink.Tests/coverlet.runsettings`: `**/obj/**/*.cs,**/Migrations/**/*.cs` (build-generated and EF migration files).

| Scope | Covered / Total Lines | Coverage |
|---|---:|---:|
| **PaymentCore Domain** (`Payment.cs`, `PaymentStates.cs`, `PaymentHistoryEntry.cs`) | 145 / 145 | **100.00%** |
| **PaymentCore Domain + Application** | 644 / 678 | **94.99%** |
| **PaymentCore Presentation** (`PaymentsController.cs`) | 80 / 83 | **96.39%** |
| **PaymentCore `InMemoryPaymentRepository.cs`** | 72 / 72 | **100.00%** |
| **PaymentCore `PaymentCoreServiceAdapters.cs`** | 171 / 218 | **78.44%** |
| **PaymentCore Domain + Application + Presentation + InMemory/Adapters** | 967 / 1051 | **92.01%** |
| **PaymentCore ALL (including un-exercised EF Core DB persistence classes)** | 1034 / 1346 | **76.82%** |

Threshold check: **>= 70% met** for PaymentCore (both Domain/Application at 94.99% and full module at 76.82%).

## 3. TDD Evidence (Person A)

Inspecting git history (`git log --author="Habiba"`) shows:
- `2610153 feat: implement payment core and idempotency` (single combined commit; not separated into red → green → refactor commits).
- `93651fe add fr2` (partial FR-20 work, without accompanying tests).
- Existing red → green → refactor sequences in `docs/tdd-evidence.md` (prior commit `f31adc0`) belong to Person C (`e8f5408` / `6d64e72` / `7828206`) and Person B (`b2c5da1` / `f6d7b8d`, `24f5b2f` / `e4b7bd1`).

**Status:** `TODO(team)` — Provide genuine red → green → refactor evidence for a Person A feature from our actual commit/development history (do not fabricate commit SHAs or outputs).

## 4. Person A Prompt Log (3 required, >= 1 rejected/corrected)

Recovered real entries for Habiba Abohamda from `git show f31adc0:docs/prompt-log.md`:

| Date | Author | Stage | Tool & Model | Summary of Prompt | Verdict & Why |
|---|---|---|---|---|---|
| 2026-11-23 | Habiba Abohamda | DevOps – Docker Configuration | ChatGPT – GPT-6 | General prompt asking how to run the backend in Docker with a database. | **Fixed** – Too general; lacked stack, env vars, networking, and persistence requirements. |
| 2026-11-23 | Habiba Abohamda | DevOps – Docker Configuration | ChatGPT – GPT-6 | Detailed .NET 10 + PostgreSQL 17 Docker/Compose prompt on port 5087 with `.env`, volume, and health check. | **Accepted** – Produced working containers verified on port 5087. |
| TODO(team) | Habiba Abohamda | TODO(team): Phase 2 Payment Core / State Pattern | TODO(team) | TODO(team): Add a real 3rd prompt from Phase 2 (including at least one rejected/corrected AI suggestion and why). | TODO(team) |

## 5. Three Lines of AI Lessons (Person A)

`TODO(team)`: Confirm or replace these with your own exact three-line reflection before final submission:
1. TODO(team) — e.g., what changed when reviewing AI output against the Student Brief §2.5 lifecycle rules.
2. TODO(team) — e.g., why concrete repository/DI inspection matters more than assuming earlier reports are accurate.
3. TODO(team) — e.g., why automated tests and database constraints must verify idempotency and authorization rather than trusting prose claims.

## 6. Known Remaining Gaps / Blockers

- **Deleted `docs/` folder in commit `93651fe`:** 32 repository docs (including `ADR-001..003`, `prompt-log.md`, `tdd-evidence.md`, `known-gaps.md`, `PayLink_Phase.pdf`) were deleted in `93651fe`. They remain recoverable from commit `f31adc0` (`git checkout f31adc0 -- docs/`).
- **Embedded `PayLink` git directory (`m PayLink`):** Commit `93651fe` added an embedded `PayLink/.git` folder.
- **EF Core DB persistence integration tests:** `EfPaymentRepository.cs` (0/128) and `EfIdempotencyStore.cs` (0/55) require a live PostgreSQL instance to execute runtime tests (model metadata and migration `20261218172529_AddPaymentStatusHistory` are verified).
- **Host execution block:** Windows Application Control (`0x800711C7`) blocks running compiled test DLLs directly on the Windows host; tests ran cleanly in Linux Docker (`mcr.microsoft.com/dotnet/sdk:10.0`).
- **Real team history:** `TODO(team)` items above (TDD sequence, 3rd prompt-log entry, State pattern pre-refactoring note/prompt/critique, and personal AI lessons).
