# PayLink finalization patch

This is a **patch-only ZIP** for the PayLink source snapshot supplied for review. It is not a replacement copy of the full repository. Copy each file into the same relative path in the matching project snapshot and allow overwrite for the listed files only.

## Included fixes

### Administrative security
- Added one shared `X-Admin-Key` authorization guard using constant-time comparison.
- Applied it to synchronous reconciliation, asynchronous reconciliation, and report retrieval.
- Reused the same guard for existing catalog administration endpoints.
- Added `ADMIN_API_KEY` to `.env.example` and Docker Compose configuration. If it is absent, administrative requests are denied.

### Notification correctness
- Added a distinct `Refunded` payment outcome instead of publishing refunded payments as `Failed`.
- Added a refund-specific notification message.
- Added a unit test for the refund notification text.

### CI and documentation
- Restored a GitHub Actions CI workflow with PostgreSQL and RabbitMQ services, Release build, migrations, tests, coverage artifact upload, and Docker image builds.
- Updated the completion status to reflect the current local test run and the actual persistence/security implementation.
- Added four tests for the admin-key guard.

## Apply and verify

1. Extract this patch into the root of the existing PayLink repository, preserving relative paths.
2. Add a strong random `ADMIN_API_KEY` to the local `.env` file. Do not commit `.env`.
3. Run the full suite with PostgreSQL and RabbitMQ available. Example PowerShell command (reads secrets without printing them):

```powershell
$cfg=@{}; Get-Content .env | ForEach-Object { if ($_ -match '^\s*([^#=]+)=(.*)$') { $cfg[$matches[1].Trim()]=$matches[2].Trim().Trim([char]34).Trim([char]39) } }; $env:ConnectionStrings__Default="Host=localhost;Port=5434;Database=$($cfg['POSTGRES_DB']);Username=$($cfg['POSTGRES_USER']);Password=$($cfg['POSTGRES_PASSWORD'])"; $env:PAYLINK_TEST_RABBITMQ_PASSWORD=$cfg['RABBITMQ_PASSWORD']; dotnet test PayLink.slnx
```

4. Review the GitHub Actions run and its coverage artifact after pushing through your normal team workflow.

## Limitations that still require external work

- The HTTP notification adapter is a real outbound HTTP integration point, but no vendor account, API key, or provider endpoint is included. Real SMS/Push delivery must be verified against the chosen provider or gateway.
- Notification events are not yet written to a transactional Outbox in the same database transaction as the payment. A broker outage at publish time can lose the notification event while preserving the payment result.
- RabbitMQ consumers provide at-least-once delivery. Cross-instance idempotency for external notification side effects needs stronger claim/lease handling and verification.
- The last recorded combined line coverage was 18.27%, below the stated 70% domain-logic target. Re-run current coverage, confirm the assignment's exact domain-logic scope, and add focused tests before claiming the target is met.
- TDD chronology, the latest GitHub Actions run, and cloud deployment remain unverified.

## Verification note

The supplied project snapshot had a local full-suite result of 311 passed, 0 failed, and 0 skipped before this patch was applied. This patch adds five tests and changes application code. The execution environment used to prepare this patch does not have the .NET SDK installed, so the updated solution could not be rebuilt or retested here. Run the command above before using the patch for submission.

This patch does not modify your original local project, Git history, GitHub branches, or tags. It excludes `.env`, `.git`, build output, and local secrets.
