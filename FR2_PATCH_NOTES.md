# FR-2 patch: Upgrade to Verified

Endpoint: `POST /api/admin/customers/{customerId}/upgrade` with header `X-Admin-Key`.

- Basic -> Verified: 200 `{ customerId, level: "Verified", changed: true }`, written to `audit_log` (`CUSTOMER_UPGRADED_TO_VERIFIED`).
- Already Verified: 200 `changed: false`, nothing changes, no audit row.
- No key: 401. Wrong key: 403. Unknown customer: 404.
- The 30,000 EGP limit applies to the next payment because the fraud chain reads the level from the database on every check.
- No migration needed (the level column already exists).

New files: `PayLink.Wallet/Application/CustomerUpgrade.cs`, `PayLink.Wallet/Infrastructure/EfCustomerLevelStore.cs`,
`PayLink.API/WalletApi/CustomerAdminEndpoints.cs`, `PayLink.Wallet.Tests/CustomerUpgradeTests.cs`.
Edited (one-line additions): `PayLink.Wallet/WalletModule.cs` (2 lines), `PayLink.API/WalletApi/WalletEndpoints.cs` (1 line).
