# PayLink – Digital Wallet and Bill Payment System

PayLink is a .NET 10 backend for digital wallet operations and bill payments in Egypt. It uses a modular-monolith architecture and provider-specific adapters for biller integrations.

## Key Features

- Wallet operations, holds, releases, and ledger-related workflows.
- Payment processing, idempotency, and payment lifecycle management.
- ElectroCo, AquaCo, and TopUpNet integrations through a shared mock-biller service.
- Flat, percentage-based, and tiered fee strategies.
- PostgreSQL persistence through Entity Framework Core.
- RabbitMQ messaging for asynchronous event workflows.
- Notification and reconciliation components.
- API and RabbitMQ health endpoints.
- OpenAPI documentation.
- Automated tests and Cobertura coverage collection.
- Docker Compose local environment.

## Technology Stack

| Area | Technology |
|---|---|
| Backend | C# / .NET 10, ASP.NET Core |
| Database | PostgreSQL 17 |
| ORM | Entity Framework Core |
| Messaging | RabbitMQ 4 (management image) |
| Containers | Docker / Docker Compose |
| API documentation | OpenAPI |
| Testing | .NET test projects / xUnit |
| Coverage | Coverlet / Cobertura |
| CI/CD | GitHub Actions |

## Prerequisites

- Git
- Docker Desktop with Docker Compose
- .NET 10 SDK (only required to build/test outside Docker)
- Bash (only required to run `scripts/deploy.sh`; Git Bash or WSL can be used on Windows)

## Run Locally (two commands after cloning)

Run the following commands from the repository root in PowerShell.

**1. Create the local environment file:**

```powershell
Copy-Item .env.example .env
```

Set the required local development values in `.env`, then start the application and its dependencies:

```powershell
docker compose up -d --build
```

Docker Compose starts four services:

| Service | Purpose | Host port |
|---|---|---|
| `api` | ASP.NET Core API | `5087` |
| `db` | PostgreSQL 17 | `5434` |
| `rabbitmq` | RabbitMQ broker and management UI | `5672`, `15672` |
| `mockbillers` | Mock ElectroCo, AquaCo, and TopUpNet provider endpoints | `5100` |

The API waits for the database, RabbitMQ, and mock-biller service health checks before startup.

## Verify the Application

Check API health:

```powershell
curl.exe http://localhost:5087/health
```

Check RabbitMQ connectivity through the API:

```powershell
curl.exe http://localhost:5087/health/rabbitmq
```

OpenAPI document:

[http://localhost:5087/openapi/v1.json](http://localhost:5087/openapi/v1.json)

RabbitMQ management UI:

[http://localhost:15672](http://localhost:15672)

Use the local RabbitMQ credentials configured in `.env`.

## Useful Docker Compose Commands

View service status:

```powershell
docker compose ps
```

Follow API logs:

```powershell
docker compose logs -f api
```

Stop the stack while preserving the database volume:

```powershell
docker compose down
```

**Destructive reset — removes the local database volume and its data:**

```powershell
docker compose down -v
```

Run the destructive reset only when you intentionally want to discard local database data.

## Run Tests

From a machine with the .NET 10 SDK installed:

```powershell
dotnet test PayLink.slnx --configuration Release
```

To collect Cobertura coverage using the repository's configured settings:

```powershell
dotnet test PayLink.slnx --configuration Release --collect:"XPlat Code Coverage" --settings PayLink.Tests\coverlet.runsettings
```

The CI workflow uploads the Cobertura XML reports and prints the domain-logic line coverage (`Domain/` and `Application/` folders, migrations excluded) in the run summary via `scripts/coverage_summary.py`. Quote only the number from the latest CI run.

## Deployment Script

The repository includes `scripts/deploy.sh`. It builds the Compose images, starts the stack, checks the API and RabbitMQ health endpoints, and attempts to restore the last recorded image tag if health verification fails.

The script expects `IMAGE_TAG` to be set. Example from Bash, run at the repository root:

```bash
IMAGE_TAG=local bash scripts/deploy.sh
```

Rollback depends on a previously recorded image tag being available. A first deployment has no previous known-good tag to restore.

## Configuration and Security

- Keep `.env` local and out of source control.
- Use GitHub Actions repository secrets for CI deployment credentials.
- Do not place real provider credentials or production secrets in `.env.example`.
- The example credentials are placeholders and must not be reused in production.
- Do not publish `.env` contents, passwords, or connection strings in logs or screenshots.

## Repository Structure

- `PayLink.API/` – ASP.NET Core API and application modules.
- `PayLink.MockBillers/` – mock service for the three biller providers.
- `PayLink.Tests/` and `PayLink.Wallet.Tests/` – automated test projects.
- `PayLink.Wallet/` – wallet, fees, fraud, persistence, and related components.
- `docs/` – requirements, architecture decisions, design notes, and AI prompt log.
- `.github/workflows/ci.yml` – GitHub Actions CI and main-branch deployment workflow.
- `docker-compose.yml` – local multi-container environment.
- `scripts/deploy.sh` – local deployment, health-check, and rollback script.
## Payment Core Integration

The Payment Core coordinates payment processing across the wallet, biller adapters, and persistence layers.

- Payment requests include a `ServiceId` that identifies the selected catalog service.
- The selected service's required fields determine the subscriber information sent to the biller.
- Payment records and idempotency data are persisted through Entity Framework Core.
- Wallet funds are held before the biller is called.
- Confirmed successful payments settle held funds.
- Confirmed biller refusals trigger a wallet release.
- Uncertain biller or wallet outcomes remain in the `Unknown` state to avoid incorrectly reporting a final result.
- Final payment events are published after confirmed `Completed`, `Failed`, or `Refunded` outcomes.

## Notifications

Payment completion, failure, and refund outcomes are published to the notification pipeline. With `Messaging:Enabled=true`, events are sent through RabbitMQ and handled by the background notification consumer; otherwise the in-process background queue is used for local development.

- SMS and Push use configurable HTTP notification gateways; the previous logging-only fake sender is not registered.
- Each gateway receives `POST` JSON with `to`, `message`, and `channel` fields. A configured API key is sent as a Bearer token.
- Provider endpoints must use HTTPS. HTTP is permitted only for localhost development.
- Delivery attempts and outcomes are persisted in PostgreSQL (`notification_delivery`) when Payment Core persistence is enabled.
- Delivery retries are bounded to four attempts. A missing endpoint or non-success provider response is a failed delivery, never a false success.

Set `NOTIFICATIONS_SMS_ENDPOINT`, `NOTIFICATIONS_SMS_API_KEY`, `NOTIFICATIONS_PUSH_ENDPOINT`, and `NOTIFICATIONS_PUSH_API_KEY` in `.env` to connect real provider gateways. The gateway must translate the common request contract to the selected SMS or push vendor. Real-world delivery requires valid provider endpoints and credentials; they are not included in source control. Notification publishing currently uses RabbitMQ delivery rather than a transactional database Outbox, so a broker outage at publish time can still result in a lost notification event even though it does not fail the payment.

## Reconciliation

Reconciliation compares persisted PayLink payment records for a biller and UTC settlement day with the submitted settlement CSV.

- The production source reads Payment Core records from PostgreSQL and matches references using the same GUID string format used by payment events.
- Both synchronous and RabbitMQ asynchronous reconciliation paths persist reports through `IReconciliationReportStore` in PostgreSQL (`reconciliation_report`).
- `GET /api/admin/reconciliation/reports/{id}` retrieves a persisted report; the async endpoint returns its report URL after queueing.
- Duplicate references, missing records, status mismatches, and amount mismatches are reported; reconciliation never moves or refunds money.
- The in-memory report store and empty payment source are registered only when no Payment Core connection string is configured, for isolated development/tests. They are not durable production storage.

Settlement CSV currently expects the header `reference,amount` and invariant decimal amounts. Unresolved `Unknown` payments require subsequent reconciliation or operational review.

## Operational Note

A successful container startup or health endpoint response confirms service readiness at that point; it does not prove that every payment scenario has passed. CI success, local deployment, and rollback execution are separate claims and should be supported by their corresponding workflow logs or runtime evidence.

## More Documentation

- **Hard Cases Test Matrix:** `docs/hard-cases-test-matrix.md`
- **TDD Evidence:** `docs/tdd-evidence.md`
- **Design Patterns Catalogue:** `docs/design-patterns-catalogue.md`
- **Load Test:** `tests/load/payments.k6.js`
- **Performance Test Documentation:** `docs/performance-test.md`
- **OpenAPI Export:** Regenerate the OpenAPI file from the running stack using `bash scripts/export-openapi.sh`.
- **Known Gaps:** `docs/known-gaps.md`

## Demo Video

🎥 **Payment Core – Demo Video (8 Minutes)**

[Watch the Payment Core Demo Video](https://drive.google.com/drive/folders/1pzJ9_eCxsay1tvGc1X09FkahdSeaxrps?usp=sharing)
