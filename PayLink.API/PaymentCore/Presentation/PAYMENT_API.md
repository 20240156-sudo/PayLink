# PayLink - Payment Core API

## Base URL

/api/payments

## 1. Create Payment

**POST** `/api/payments`

Creates and processes a new payment.

### Headers

| Header | Required | Description |
|---|---|---|
| Content-Type | Yes | application/json |
| Idempotency-Key | Yes | Unique key to prevent duplicate payments |

### Request Body

```json
{
  "customerId": "00000000-0000-0000-0000-000000000001",
  "billerCode": "ELECTROCO",
  "amount": 150.00,
  "currency": "EGP",
  "customerContact": "+201000000000",
  "billerParameters": {
    "meterNumber": "123456789"
  }
}
```

### Responses

| HTTP Status | Meaning |
|---|---|
| 200 | Payment completed successfully |
| 202 | Payment outcome is unknown or pending |
| 400 | Invalid request or processing error |
| 409 | Idempotency conflict or request in progress |
| 422 | Payment rejected or biller refused and funds released |

### Idempotency Behavior

- Same key + same request: returns the original result.
- Same key + different request: returns 409 Conflict.
- Same key while processing: returns 409 Conflict.
- Unknown payment outcomes must not trigger automatic fund release.
- Unknown outcomes enqueue status-only requery using the configured 1, 5 and 15 minute offsets; the original biller Pay request is never replayed.
- Payment and idempotency data are stored in PostgreSQL and survive application restarts.

---

## 2. Get Payment Status

**GET** `/api/payments/{paymentId}`

Retrieves the current status of a payment.

### Path Parameters

| Parameter | Type | Required |
|---|---|---|
| paymentId | UUID | Yes |

### Responses

| HTTP Status | Meaning |
|---|---|
| 200 | Payment found |
| 404 | Payment not found |

### Example Response

```json
{
  "paymentId": "00000000-0000-0000-0000-000000000001",
  "status": "Unknown",
  "amount": 150.00,
  "currency": "EGP"
}
```

---

## Payment Lifecycle

- Initiated
- FundsHeld
- SentToBiller
- Completed
- Failed
- Unknown
- Rejected
- Refunded

### Important Business Rules

1. The biller code and required subscriber fields are resolved from Part B's catalog before money is reserved.
2. Fraud and fee checks use Part B's actual services.
3. Funds are held through Part B's EF-backed wallet gateway before Part C is called.
4. Part C's Confirmed / Accepted / Refused / Timeout results map to Completed / Pending / Refused / Unknown.
5. A refused payment becomes Refunded only after Part B confirms the hold release.
6. Unknown outcomes keep funds held and are status-queried; the Pay request is never blindly replayed.
7. Payment and idempotency records are stored in PostgreSQL; Part B's EF migrations run at startup.

## OpenAPI

In Development environment, the OpenAPI document is exposed at:

`/openapi/v1.json`
