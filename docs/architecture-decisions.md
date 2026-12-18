# PayLink Architecture Decisions

This document provides an index of the accepted architectural decisions for PayLink.

## Architecture Decision Records

| ADR | Decision | File |
|---|---|---|
| ADR-001 | Hexagonal Modular Monolith Architecture | [ADR-001-architecture-style.md](adr/ADR-001-architecture-style.md) |
| ADR-002 | Hybrid Module Communication Strategy | [ADR-002-module-communication.md](adr/ADR-002-module-communication.md) |
| ADR-003 | Module-Level Data Ownership | [ADR-003-data-ownership.md](adr/ADR-003-data-ownership.md) |

## Current Architecture

PayLink follows a Hexagonal Modular Monolith architecture with a shared PostgreSQL database.

Core payment and biller operations use interface-based communication. Notifications and Reconciliation use RabbitMQ for asynchronous message processing.

Docker Compose provides the local environment for the API, PostgreSQL, Mock Billers, and RabbitMQ.

## Documentation Scope

Each ADR documents its context, decision, alternatives, rationale, consequences, and implementation status.

Future architectural changes should be documented through additional ADRs.