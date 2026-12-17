# PayLink

PayLink is a .NET 10 backend project for wallet-based bill payments. The current repository includes the Biller Integration module (ElectroCo, AquaCo and TopUpNet adapters), mock biller services, Docker Compose infrastructure, RabbitMQ connection infrastructure, and automated tests.

## Prerequisites

- .NET 10 SDK
- Docker Desktop with Docker Compose
- Git

## Run locally

1. Copy `.env.example` to `.env` (`copy .env.example .env` in Windows CMD, or `cp .env.example .env` in a Unix shell).
2. Replace the placeholder passwords in `.env` with local development values.
3. Start the services:

```bash
docker compose up -d --build
```

4. Check the API:

```bash
curl http://localhost:5087/health
curl http://localhost:5087/health/rabbitmq
```

The mock biller control endpoint is available at `http://localhost:5100/control`. For example, set AquaCo to refuse requests:

```bash
curl -X POST http://localhost:5100/control/aquaco/refuse
```

Available mock modes are documented in `PayLink.MockBillers/MockModes.cs`.

## Build and test

```bash
dotnet restore PayLink.slnx
dotnet format PayLink.slnx --verify-no-changes --no-restore
dotnet build PayLink.slnx --configuration Release
dotnet test PayLink.slnx --configuration Release --collect:"XPlat Code Coverage" --settings PayLink.Tests/coverlet.runsettings
```

The GitHub Actions workflow runs formatting, the static floating-point declaration guard, Release build, tests with Cobertura coverage, and Docker image builds.

## Architecture and project documentation

- `docs/adr/` — architecture decision records.
- `docs/design/` — source files for UML and sequence diagrams.
- `docs/quality-attributes-analysis.md` — NFR analysis and verification status.
- `docs/part-d-completion-status.md` — implemented work, historical verification, and blockers.
- `docs/deployment-comparison.md` — deployment platform comparison.
- `docs/prompt-log.md` — AI prompt and correction log.

## Current implementation boundaries

This repository snapshot does not yet contain the Accounts/Wallet/Ledger, Payment Processing, Fees, Notifications, Fraud, or Reconciliation business modules. RabbitMQ connection infrastructure is present, but event publishers, consumers, and event contracts are not implemented. The biller adapter contracts currently use team-defined mock payloads and must be aligned with instructor-provided contracts before production use.

Consequently, NFR-02 (100 payments/second through the payment flow) and NFR-05 (audit records for every ledger movement) cannot be fully demonstrated by this snapshot. Coverage is measured for the code that exists; it must not be described as 70% coverage of a separate domain layer because no separate domain assembly exists yet.
