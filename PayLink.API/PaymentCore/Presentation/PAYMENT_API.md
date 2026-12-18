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
  "serviceId": "00000000-0000-0000-0000-000000000010",
  "billerCode": "ELECTROCO",
  "amount": 150.00,
  "currency": "EGP",
  "billerParameters": {
    "accountNumber": "123456789"
  }
}
```

`serviceId` is required and must identify an active catalog service. `billerCode` must match the biller that owns that service. The amount must be within the service's configured minimum and maximum.

### Responses

| HTTP Status | Meaning |
|---|---|
| 200 | Payment completed successfully |
| 202 | Payment outcome is unknown, pending, or `WALLET_HOLD_UNKNOWN` (stays `Initiated` for reconciliation) |
| 400 | Invalid request or processing error |
| 409 | Idempotency conflict or request in progress |
| 422 | Payment rejected, biller refused (`Refunded`), or release unconfirmed (`Failed` / `RELEASE_UNKNOWN`) |

### Idempotency Behavior

- Same key + same request: returns the original result.
- Same key + different request: returns 409 Conflict.
- Same key while processing: returns 409 Conflict.
- Idempotency records are persisted in PostgreSQL and survive application restarts.
- Unknown payment outcomes must not trigger automatic fund release.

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

## 3. Search Payment and Full History (FR-20 — Support / Admin)

**GET** `/api/admin/payments?reference={reference}`

Searches for a payment by its external reference (`PaymentId` in 32-char `N` format or hyphenated `D` format, or exact `BillerReference`) and returns payment details with the complete chronological status history.

### Headers

| Header | Required | Description |
|---|---|---|
| X-Admin-Key | Yes | Shared admin API key configured by `Admin:ApiKey` |

### Query Parameters

| Parameter | Type | Required | Description |
|---|---|---|---|
| reference | string | Yes | `PaymentId` (`N` or `D` format) or `BillerReference` |

### Responses

| HTTP Status | Meaning |
|---|---|
| 200 | Payment found with full chronological status history |
| 400 | Missing or blank `reference` query parameter |
| 401 | Missing `X-Admin-Key` header |
| 403 | Invalid `X-Admin-Key` header or `Admin:ApiKey` not configured |
| 404 | No payment found for the given reference |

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

1. Funds must be held before sending payment to the biller.
2. A refused biller payment moves to Failed.
3. Funds are released only after a confirmed release operation.
4. Failed moves to Refunded only after successful release confirmation.
5. Unknown payments retain their held funds until the outcome is confirmed.
6. Completed, Rejected and Refunded are final states.

## OpenAPI

In Development environment, the OpenAPI document is exposed at:

`/openapi/v1.json`
