# PayLink - Payment Core Design

## 1. Responsibility

Payment Core coordinates the complete payment lifecycle.

It does not directly implement:
- Wallet and Ledger operations.
- Fraud detection rules.
- Fee calculation rules.
- Biller-specific communication protocols.
- Infrastructure and message delivery.

These responsibilities are accessed through abstractions.

## 2. Architecture

Payment API
    |
    v
Payment Orchestrator
    |
    +---- Payment Repository
    |
    +---- Idempotency Service
    |
    +---- Fraud Checker (Person B)
    |
    +---- Fee Calculator (Person B)
    |
    +---- Wallet Gateway (Person B)
    |
    +---- Biller Gateway (Person C)
    |
    v
Payment Domain

## 3. State Pattern

The Payment entity delegates state transitions to IPaymentState.

Allowed transitions:

Initiated -> FundsHeld
Initiated -> Rejected

FundsHeld -> SentToBiller

SentToBiller -> Completed
SentToBiller -> Failed
SentToBiller -> Unknown

Unknown -> Completed
Unknown -> Failed

Failed -> Refunded

Completed, Rejected and Refunded are final states.

## 4. Hard Case 3 - Biller Refusal After Funds Hold

Scenario:
The wallet successfully holds the payment amount, but the biller refuses the payment.

Expected flow:

1. Create Payment.
2. Perform fraud validation.
3. Calculate fees.
4. Hold wallet funds.
5. Transition to FundsHeld.
6. Send request to biller.
7. Biller returns Refused.
8. Transition to Failed.
9. Request wallet fund release.
10. Wait for confirmed release.
11. Transition to Refunded only after successful release.

If release fails or cannot be confirmed:
- Keep the payment in Failed.
- Do not claim that funds were refunded.
- Raise an operational reconciliation requirement.

## 5. Hard Case 8 - Adding a New Biller

Scenario:
A new biller must be integrated without changing Payment Core.

Expected approach:

1. Person C implements a new biller adapter.
2. The adapter implements IBillerGateway or the agreed biller abstraction.
3. Register the adapter through dependency injection/configuration.
4. Payment Core continues using the same contract.
5. No biller-specific protocol logic is added to PaymentOrchestrator.

## 6. Idempotency

- Every create-payment request requires an Idempotency-Key.
- Same key and same request must not create a duplicate payment.
- Same key and different request must return Conflict.
- Concurrent requests must be protected by atomic key acquisition.
- Production storage must persist idempotency records.

## 7. Unknown Outcomes

Unknown means the biller outcome is not confirmed.

- Never release funds automatically.
- Preserve the payment ID.
- Accept later confirmed status updates.
- Reconcile unresolved payments.

## 8. Production Requirements

Before production:

- Replace in-memory stores with persistent implementations.
- Ensure wallet hold, release and settlement operations are idempotent.
- Implement recovery for interrupted requests.
- Add authorization to payment status lookup.
- Integrate actual fraud, fee, wallet and biller services.
- Add structured logging and monitoring.
