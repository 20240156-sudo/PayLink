# Payment Core - Acceptance Criteria

## Scenario 1: Successful Payment

Given:
- Valid payment request.
- Fraud check approved.
- Wallet has sufficient funds.
- Biller accepts the payment.

Expected:
- Payment is created.
- Funds are held.
- Payment is sent to the biller.
- Funds are settled.
- Final status is Completed.

## Scenario 2: Fraud Rejection

Given:
- Fraud check rejects the request.

Expected:
- Payment must not be sent to the biller.
- Wallet funds must not be held.
- The request returns a rejection result.

## Scenario 3: Biller Refusal After Funds Held

Given:
- Wallet successfully holds funds.
- Biller refuses the payment.

Expected:
- Payment transitions to Failed.
- Wallet release is requested.
- If release succeeds, Payment transitions to Refunded.
- If release fails or is uncertain, Payment remains Failed.
- The response must not claim a successful refund unless confirmed.

## Scenario 4: Biller Timeout

Given:
- Funds are held.
- Biller response cannot be confirmed.

Expected:
- Payment transitions to Unknown.
- Funds must not be released automatically.
- The payment can be reconciled later.

## Scenario 5: Idempotent Retry

Given:
- A request was already processed.
- The same Idempotency-Key and same request are submitted again.

Expected:
- No duplicate payment is created.
- The original result is returned.

## Scenario 6: Idempotency Conflict

Given:
- An Idempotency-Key was used with a different request body.

Expected:
- Return Conflict.
- Do not create another payment.

## Scenario 7: Concurrent Requests

Given:
- Two requests arrive with the same Idempotency-Key simultaneously.

Expected:
- Only one request acquires the key.
- The other request receives an in-progress or replay result.
- No duplicate payment is created.

## Scenario 8: New Biller Integration

Given:
- A new biller adapter is implemented and registered.

Expected:
- Payment Core uses the existing IBillerGateway contract.
- No biller-specific changes are required in PaymentOrchestrator.
- Existing biller integrations continue working.

## Scenario 9: Payment Status Lookup

Given:
- A valid PaymentId.

Expected:
- Return the current payment status.
- Return NotFound if the payment does not exist.
- Enforce authorization before exposing payment details.
