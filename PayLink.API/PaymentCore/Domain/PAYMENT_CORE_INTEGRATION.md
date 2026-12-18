# Payment Core Integration Checklist

## Person B - Wallet, Fraud and Fees

### Fraud
- [x] Implement IPaymentFraudChecker adapter over Wallet FraudService.
- [x] Return FraudCheckResult.
- [x] Provide a rejection reason when applicable.

### Fees
- [x] Implement service-aware IPaymentFeeCalculator adapter over Wallet fee engine.
- [x] Return FeeCalculationResult.
- [x] Ensure TotalAmount = Amount + FeeAmount.

### Wallet
- [x] Implement IWalletPaymentGateway adapter over EF wallet gateway.
- [x] Implement HoldFundsAsync.
- [x] Implement ReleaseFundsAsync.
- [x] Implement SettleFundsAsync.
- [x] Use payment ID as the wallet operation ID; Wallet ledger enforces unique operations.
- [x] Map wallet operation outcomes to confirmed Payment Core results.

### Persistence
- [x] Define Payment Core-owned PostgreSQL tables and a separate migration history (ADR-003).
- [x] Implement EF Core IPaymentRepository.
- [x] Implement EF Core persistent Idempotency Store.
- [x] Enforce unique Idempotency-Key with the database primary key.
- [x] Use atomic unique-key insert for acquisition.

## Person C - Biller Integration

- [x] Implement IBillerGateway adapter over BillerAdapterFactory.
- [x] Map confirmed biller response to Completed.
- [x] Map refused biller response to Refused.
- [x] Map accepted/pending biller response to Pending.
- [x] Map timeout to an uncertain outcome.
- [x] Preserve PaymentId in biller requests.
- [x] Keep biller-specific protocols behind IBillerAdapter.

## Person A - Payment Core

- [x] Payment lifecycle and State Pattern.
- [x] Payment orchestration foundation.
- [x] Idempotency abstraction.
- [x] Payment repository abstraction.
- [x] Create Payment endpoint.
- [x] Get Payment Status endpoint.
- [x] Add DI registrations and adapters for Wallet and Biller modules.
- [ ] Run full integration tests against PostgreSQL and MockBillers.
- [ ] Final automated tests.
- [ ] Minimum 70% module coverage.
- [ ] Pay-a-Bill demo.
