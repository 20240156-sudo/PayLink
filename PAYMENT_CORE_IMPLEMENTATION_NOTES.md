# Payment Core integration implementation

This patch adds the first end-to-end Payment Core integration layer on top of the supplied project snapshot.

## Implemented in source

- Added required `serviceId` to the create-payment request and request validation.
- Validates that the selected service exists, is active, matches the supplied biller code, accepts the requested amount, and has a registered Part C adapter before funds are held.
- Added Payment Core-owned PostgreSQL tables for payment records and idempotency records, with a separate EF migration history table (`__ef_migrations_payment_core`) to preserve ADR-003 ownership.
- Added EF Core payment repository and persistent idempotency store.
- Persists customer, service, biller, amount, fee, total, currency, status, created timestamp, and biller reference.
- Added adapters from Payment Core to Wallet Fraud, Fees, Wallet ledger operations, and Part C's `BillerAdapterFactory`.
- Registered the orchestrator and adapters in DI.
- Added a validator test for missing `serviceId` and updated existing request fixtures.

## Apply and verify

1. Copy the changed files from this patch over the matching paths in the repository.
2. Ensure `ConnectionStrings:Default` points to the existing PostgreSQL database.
3. Keep `Database:MigrateOnStartup=true` for the first deployment so both Wallet and Payment Core migrations run. The Payment Core migration history is separate.
4. Build and run tests:

   ```powershell
   dotnet restore PayLink.slnx
   dotnet build PayLink.slnx --no-restore
   dotnet test PayLink.slnx --no-build
   ```

5. Test `POST /api/payments` with a real active `serviceId`, matching `billerCode`, valid subscriber parameter, and an `Idempotency-Key` header. Repeat the same request/key and confirm the stored response is replayed. Restart the API and confirm `GET /api/payments/{id}` still returns the payment.

## Important verification boundary

The current authoring environment does not contain the .NET SDK, so compilation, EF migration execution, PostgreSQL integration, and the test suite have **not** been run here. Do not merge or deploy this patch until the commands above pass. Reconciliation and notification deduplication are intentionally not changed in this patch; they should be wired to the now-persistent Payment Core after this layer passes verification.
