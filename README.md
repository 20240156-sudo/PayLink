# PayLink – Digital Wallet and Bill Payment System

PayLink is a .NET 10 backend system for digital wallet operations and bill payments. It is designed around modular architecture and integrates with external billers through adapter-based integrations.

The solution includes wallet and payment-related modules, biller integrations, mock biller services, PostgreSQL persistence, RabbitMQ messaging, notification and reconciliation components, and automated tests.

## Key Features

- **Wallet Management:** Wallet-related application services, data access, and fee configuration.
- **Payment Processing:** Payment Core components and payment-related application flows.
- **Biller Integration:** Adapter-based integrations for ElectroCo, AquaCo, and TopUpNet.
- **Fee Management:** Configurable flat, percentage-based, and tiered fee strategies.
- **Messaging:** RabbitMQ-based asynchronous communication.
- **Notifications:** Payment-event publishing and notification consumption.
- **Reconciliation:** Synchronous and asynchronous reconciliation endpoints and messaging components.
- **Health Monitoring:** API and RabbitMQ health checks.
- **API Documentation:** OpenAPI document exposed by the API.
- **Automated Testing:** Unit and integration tests with coverage collection.
- **Containerization:** Docker Compose setup for local development.

## Technology Stack

| Area | Technology |
|---|---|
| Backend | C# / .NET 10 |
| Database | PostgreSQL |
| Messaging | RabbitMQ |
| Containers | Docker / Docker Compose |
| API Documentation | OpenAPI |
| Testing | xUnit |
| CI/CD | GitHub Actions |
| ORM | Entity Framework Core |

## Prerequisites

- .NET 10 SDK
- Docker Desktop with Docker Compose
- Git

## Run Locally

Clone the repository and open its root directory.

Create your local environment file:

```bash
copy .env.example .env
```

Edit `.env` and replace both placeholder passwords with strong local-only values. Do not commit `.env` or share real credentials. The Compose configuration requires `RABBITMQ_PASSWORD` and `POSTGRES_PASSWORD`; it does not fall back to a known default. Then start the application and its dependencies:

```bash
docker compose up -d --build
```

### Verify the Application

API health:

```bash
curl http://localhost:5087/health
```

RabbitMQ health:

```bash
curl http://localhost:5087/health/rabbitmq
```

OpenAPI document:

[http://localhost:5087/openapi/v1.json](http://localhost:5087/openapi/v
