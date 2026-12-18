# PayLink - Pay a Bill Demo

## Objective
Demonstrate the Payment Core payment lifecycle through the REST API.

## Endpoint
POST /api/payments

## Headers
Content-Type: application/json
Idempotency-Key: demo-payment-001

## Request
{
  "customerId": "11111111-1111-1111-1111-111111111111",
  "serviceId": "22222222-2222-2222-2222-222222222222",
  "customerContact": "demo@paylink.local",
  "billerCode": "ELECTROCO",
  "amount": 100,
  "currency": "EGP",
  "billerParameters": {
    "meterNumber": "123456789"
  }
}

## Demo Scenarios

### 1. Successful Payment
Expected status: Completed
- Fraud check passes.
- Fees are calculated.
- Wallet holds funds.
- Biller confirms payment.
- Wallet settles funds.

### 2. Biller Refusal
Expected status: Refunded (if release succeeds).
- Wallet holds funds.
- Biller refuses payment.
- Wallet releases funds.

### 3. Biller Timeout
Expected status: Unknown.
- Wallet holds funds.
- Biller outcome is not confirmed.
- Funds are not automatically released.

### 4. Idempotency
Send the same request twice with the same key.
Expected:
- One payment is created.
- The original response is replayed.

### 5. Idempotency Conflict
Send a different request with the same key.
Expected:
- HTTP 409 Conflict.
- No duplicate payment.

## Payment Status
GET /api/payments/{paymentId}

Expected:
- 200 OK when payment exists.
- 404 Not Found when payment does not exist.

## Notes
The demo requires registered implementations of:
- IPaymentFraudChecker
- IPaymentFeeCalculator
- IWalletPaymentGateway
- IBillerGateway

In-memory repositories are for development only.
