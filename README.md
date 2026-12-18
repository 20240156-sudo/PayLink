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
| `db` | PostgreSQL 17 | `5432` |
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

The CI workflow uploads the generated Cobertura XML reports as a workflow artifact. The merged 90.61% result documented in the Phase 2 report is a separately calculated result for the selected source scope; it should not be described as a solution-wide percentage.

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
- Final payment events are published only after a confirmed `Completed` or `Refunded` outcome.

## Reconciliation

Reconciliation compares persisted PayLink payment records with biller settlement reports.

- Payment records are loaded from the Payment Core database.
- Settlement reports are parsed using their reference and amount fields.
- Duplicate references are reported instead of causing reconciliation to fail.
- The current biller payment reference uses the payment GUID in `N` format.
- Reconciliation reports differences; it does not independently move or refund money.

**Implementation limitations:** Reconciliation report storage remains in-memory, and notification delivery does not yet use a transactional Outbox. Unresolved `Unknown` payments require subsequent reconciliation or operational review.

## Operational Note

A successful container startup or health endpoint response confirms service readiness at that point; it does not prove that every payment scenario has passed. CI success, local deployment, and rollback execution are separate claims and should be supported by their corresponding workflow logs or runtime evidence.
