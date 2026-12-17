# PayLink

PayLink is a .NET 10 backend project for wallet-based bill payments. This repository snapshot includes the Biller Integration module (ElectroCo, AquaCo, and TopUpNet adapters), mock biller services, Docker Compose infrastructure, RabbitMQ messaging infrastructure, notification and reconciliation messaging components, and automated tests.

## Prerequisites

- .NET 10 SDK
- Docker Desktop with Docker Compose
- Git

## Run locally

1. Create the local environment file:

```cmd
copy .env.example .env
```

2. Replace placeholder values in `.env` with local development values.

3. Start the application and its dependencies:

```bash
docker compose up -d --build
```

4. Verify the API and RabbitMQ health endpoints:

```bash
curl http://localhost:5087/health
curl http://localhost:5087/health/rabbitmq
```

5. Verify the generated OpenAPI document:

   `http://localhost:5087/openapi/v1.json`

The mock biller control endpoint is available at `http://localhost:5100/control`. For example:

```bash
curl -X POST http://localhost:5100/control/aquaco/refuse
```

Available mock modes are documented in `PayLink.MockBillers/MockModes.cs`.

## Build, test, and format

```bash
dotnet restore PayLink.slnx
dotnet format PayLink.slnx --verify-no-changes --no-restore
dotnet build PayLink.slnx --configuration Release
dotnet test PayLink.slnx --configuration Release --collect:"XPlat Code Coverage" --settings PayLink.Tests/coverlet.runsettings
```

The GitHub Actions workflow runs formatting checks, a static floating-point declaration guard, a Release build, tests with Cobertura coverage collection, and Docker image builds.

## Architecture and project documentation

- `docs/adr/` — Architecture Decision Records.
- `docs/design/` — UML, sequence diagrams, and Observer Pattern documentation.
- `docs/architecture-decisions.md` — Architecture overview and decision index.
- `docs/quality-attributes-analysis.md` — NFR analysis and verification status.
- `docs/part-d-completion-status.md` — Implemented work, verification history, and remaining limitations.
- `docs/deployment-comparison.md` — Deployment platform comparison.
- `docs/prompt-log.md` — AI prompt and correction log.

## Current implementation and limitations

### Implemented

- Biller adapter abstraction and adapters for ElectroCo, AquaCo, and TopUpNet.
- Docker Compose infrastructure for the API, PostgreSQL, RabbitMQ, and mock billers.
- API and RabbitMQ health checks.
- OpenAPI 3.1.1 document exposed at `/openapi/v1.json`.
- RabbitMQ publishing and consumer infrastructure, including durable queues, publisher confirmations, acknowledgements, and dead-letter queues.
- Notification payment-event publishing and notification consumption.
- Asynchronous reconciliation message publishing and consumption.
- Synchronous and asynchronous reconciliation API endpoints.
- Automated tests and GitHub Actions CI workflow.

### Known limitations

- The complete Accounts/Wallet/Ledger and Payment Processing business flows are not included in this repository snapshot.
- Reconciliation currently uses `EmptyPaymentRecordSource`, so it does not yet compare settlement files against real persisted payment records.
- Reconciliation reports are stored in memory and are not persistent across application restarts.
- Notification delivery currently uses a logging sender rather than production SMS or push providers.
- Payment-event integration must be verified against the final Payment module and agreed team event contracts.
- Admin reconciliation endpoints still require the agreed authentication and authorization integration.
- NFRs that depend on missing business modules, including duplicate-charge prevention, payment throughput, ledger auditing, and fee-rounding acceptance tests, cannot be claimed as fully verified by this snapshot.

Coverage results apply only to the code included in the measured test run. They must not be represented as coverage of business modules that are not present.