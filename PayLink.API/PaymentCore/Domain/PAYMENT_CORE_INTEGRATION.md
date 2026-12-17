# Payment Core Integration Checklist

## Person B - Wallet, Fraud and Fees

### Fraud
- [ ] Implement IPaymentFraudChecker.
- [ ] Return FraudCheckResult.
- [ ] Provide a rejection reason when applicable.

### Fees
- [ ] Implement IPaymentFeeCalculator.
- [ ] Return FeeCalculationResult.
- [ ] Ensure TotalAmount = Amount + FeeAmount.

### Wallet
- [ ] Implement IWalletPaymentGateway.
- [ ] Implement HoldFundsAsync.
- [ ] Implement ReleaseFundsAsync.
- [ ] Implement SettleFundsAsync.
- [ ] Ensure operations are idempotent.
- [ ] Return confirmed operation results.

### Persistence
- [ ] Agree on Payment persistence schema.
- [ ] Implement IPaymentRepository.
- [ ] Implement persistent Idempotency Store.
- [ ] Enforce unique Idempotency-Key.
- [ ] Ensure atomic acquisition.

## Person C - Biller Integration

- [ ] Implement IBillerGateway.
- [ ] Support Completed response.
- [ ] Support Refused response.
- [ ] Support Pending response.
- [ ] Map timeout to an uncertain outcome.
- [ ] Preserve PaymentId in biller requests.
- [ ] Keep biller-specific protocols outside Payment Core.

## Person A - Payment Core

- [x] Payment lifecycle and State Pattern.
- [x] Payment orchestration foundation.
- [x] Idempotency abstraction.
- [x] Payment repository abstraction.
- [x] Create Payment endpoint.
- [x] Get Payment Status endpoint.
- [ ] Final integration with B and C.
- [ ] Final automated tests.
- [ ] Minimum 70% module coverage.
- [ ] Pay-a-Bill demo.
