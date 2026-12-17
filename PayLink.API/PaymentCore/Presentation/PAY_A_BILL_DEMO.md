# Pay a Bill – End-to-End Demo (Part A)

## Start the integrated application

From the repository root:

```bash
cp .env.example .env
docker compose up --build -d
```

The API applies Part B's EF Core migrations and initializes the Part A payment/idempotency tables on startup.

- API: `http://localhost:5087`
- OpenAPI: `http://localhost:5087/openapi/v1.json`
- Mock billers: `http://localhost:5100`

## 1. Register a customer

`POST /api/auth/register`

```json
{
  "name": "Demo Customer",
  "phoneNumber": "01012345678",
  "password": "demo123456"
}
```

Copy `customerId` from the response.

## 2. Add wallet funds

`POST /api/wallet/{customerId}/top-up`

```json
{
  "amount": 500,
  "operationId": "demo-topup-001"
}
```

## 3. Pay an ElectroCo bill

`POST /api/payments`

Header: `Idempotency-Key: demo-electroco-payment-001`

```json
{
  "customerId": "<customerId-from-registration>",
  "billerCode": "ELECTROCO",
  "amount": 100,
  "currency": "EGP",
  "customerContact": "+201012345678",
  "billerParameters": {
    "meterNumber": "METER-12345"
  }
}
```

Expected result with the mock in `normal` mode: payment `Completed`, wallet hold settled, and the configured Electricity fee credited to the platform wallet.

## 4. Verify persistence and idempotency

- Repeat the exact request with the same `Idempotency-Key`: the original response is returned with `IsReplay=true` and no second biller Pay call.
- Reuse the key with a different payload: the API returns `409 IDEMPOTENCY_CONFLICT`.
- Query `GET /api/payments/{paymentId}` to read the persisted status.

## 5. Demonstrate refusal and refund (Hard Case 3)

Set the mock to refuse:

`POST http://localhost:5100/control/electroco/refuse`

Submit another payment using a new idempotency key. Expected result: the biller refuses, Part B's wallet release operation runs, and the payment becomes `Refunded` only after the wallet confirms release.

Reset the mock:

`POST http://localhost:5100/control/electroco/normal`

## 6. Demonstrate timeout / unknown outcome

Set the mock to silent:

`POST http://localhost:5100/control/electroco/silent`

Submit a payment. Expected result: API returns `202`, payment remains `Unknown`, held funds are not released, and a background worker performs status-only requery at the configured offsets. It never repeats the financial Pay request.

Reset the mock to `normal` after the demonstration.
