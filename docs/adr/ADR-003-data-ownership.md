# ADR-003: Module-Level Data Ownership

## Status
Accepted — Logical data ownership is adopted within the shared PostgreSQL database.

## Context
PayLink is designed as a modular monolith. Its modules manage related business data, including customers, agents, wallets, payments, ledger entries, biller services, refunds, notifications, and reconciliation records.

The Entity Relationship Diagram describes these entities and their relationships in a shared relational data model.

Although the modules run as part of one application and currently use a shared database, unrestricted access to every table would create tight coupling. Changes made by one module could unintentionally affect another module's business rules or data integrity.

The architecture therefore needs clear ownership boundaries while preserving the ability to perform transactional operations across related data when required.

## Decision
Adopt a **Shared Database with Module-Level Data Ownership** strategy.

A single PostgreSQL database is used, but each module is the logical owner of its assigned tables and is responsible for enforcing their business rules and maintaining their integrity.

The logical ownership is defined as follows:

| Module / Responsibility | Owned Data |
|---|---|
| Customer and Agent Management | `customer`, `agent`, `staff_user` |
| Wallet and Ledger | `wallet`, `ledger_entry` |
| Payment Processing | `payment`, `payment_status_history` |
| Biller Integration and Catalog | `biller`, `biller_service`, `service_required_field`, `biller_callback_log` |
| Fees and Promotions | `fee_rule`, `promotion` |
| Refunds and Commission Management | `refund`, `commission_adjustment` |
| Notifications | `notification` |
| Reconciliation | `settlement_file`, `settlement_record`, `reconciliation_difference` |
| Platform Administration | `system_config`, `audit_log` |

### Ownership Rules

1. **Single Logical Owner:** Each table has one responsible module. Other modules must not directly modify data owned by another module.

2. **Interface-Based Access:** When a module needs another module's data or functionality, it should use an explicitly defined interface or application-level contract rather than depending on another module's internal implementation.

3. **Database Relationships:** Foreign keys and relational constraints may connect entities owned by different modules where required by the data model. These relationships do not transfer ownership of the referenced data.

4. **Transactional Integrity:** Operations that require consistent updates across related records must preserve the necessary transaction boundaries. For example, payment processing and its corresponding financial ledger updates must remain consistent.

5. **Future Evolution:** Module ownership boundaries should make it possible to introduce separate schemas or databases in the future without changing the business responsibilities of each module.

## Alternatives Considered

### Alternative 1: Shared Database with Unrestricted Table Access

All modules can read and modify any database table directly.

**Advantages:**
- Simple initial implementation.
- Straightforward joins and queries across the entire data model.
- No additional infrastructure required.

**Disadvantages:**
- Creates tight coupling between modules.
- Makes business rules harder to enforce consistently.
- Changes in one module can unexpectedly affect other modules.
- Makes future module extraction more difficult.

### Alternative 2: Database per Module

Each module owns and operates a separate database.

**Advantages:**
- Strong data isolation.
- Independent database scaling and evolution.
- Clear ownership boundaries.
- Supports future microservice extraction.

**Disadvantages:**
- Adds operational and deployment complexity.
- Cross-module queries become more difficult.
- Requires asynchronous communication or distributed coordination for some workflows.
- Makes transactional consistency across modules more challenging.

### Alternative 3: Shared Database with Module-Level Data Ownership

All modules use one PostgreSQL database, but each module is responsible for its own tables and exposes access through defined contracts.

**Advantages:**
- Preserves the simplicity of a single database deployment.
- Establishes clear module boundaries.
- Supports transactional consistency where required.
- Reduces direct dependencies on other modules' internal data structures.
- Provides a gradual path toward future database separation.

**Disadvantages:**
- Requires discipline to prevent unauthorized cross-module writes.
- Modules remain dependent on a shared database infrastructure.
- Cross-module transactions and relationships require careful coordination.

## Consequences

### Positive Consequences
- Each module has clear responsibility for its data and business rules.
- Reduces accidental coupling through direct database modifications.
- Supports the modular monolith architecture.
- Keeps the current deployment manageable with one PostgreSQL instance.
- Creates clearer boundaries for future module extraction.

### Negative Consequences
- Developers must respect ownership boundaries even though tables exist in the same database.
- Cross-module operations require explicit contracts and coordination.
- The shared database remains a common infrastructure dependency.

## Implementation Status
- The ER Diagram documents the shared relational data model and its foreign-key relationships.
- Logical ownership is defined by this ADR.
- The current architecture uses a shared PostgreSQL database.
- Separate databases or schemas for individual modules are not currently required.
### Current Repository Scope

The ownership table above is the target model. Checked against the repository on 18 December 2026:

- **Stored in PostgreSQL through migrations (8 tables):** `customer`, `agent`, `staff_user`, `wallet`, `ledger_entry`, `biller`, `biller_service`, `audit_log`.
- **Held in memory, not in the database:** payments and idempotency records (`InMemoryPaymentRepository`, `InMemoryIdempotencyStore`) and reconciliation reports (`ReportStore`). They are lost on restart.
- **Not yet created:** `payment_status_history`, `fee_rule`, `promotion`, `refund`, `commission_adjustment`, `notification`, `settlement_file`, `settlement_record`, `reconciliation_difference`, `system_config`, `service_required_field`, `biller_callback_log`.
- **Deviation from the ownership table:** the `biller` and `biller_service` tables are mapped in the Wallet module's database context, so the Wallet project currently holds the Catalog tables as well.

The brief asks for at least 10 tables with migrations in the repository, so more tables must be added before submission.

The shared database decision stands. Ownership is enforced by convention and review, not by the database.
