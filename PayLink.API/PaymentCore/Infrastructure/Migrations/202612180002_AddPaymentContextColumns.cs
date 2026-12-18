using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PayLink.API.PaymentCore.Infrastructure.Migrations;

[DbContext(typeof(PaymentDbContext))]
[Migration("202612180002_AddPaymentContextColumns")]
public sealed class AddPaymentContextColumns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE payment_core_payments
                ADD COLUMN IF NOT EXISTS "CustomerId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
                ADD COLUMN IF NOT EXISTS "BillerId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
                ADD COLUMN IF NOT EXISTS "ServiceId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
                ADD COLUMN IF NOT EXISTS "AgentId" uuid NULL,
                ADD COLUMN IF NOT EXISTS "BillerCode" varchar(50) NOT NULL DEFAULT '',
                ADD COLUMN IF NOT EXISTS "FeeAmount" numeric(18,2) NOT NULL DEFAULT 0,
                ADD COLUMN IF NOT EXISTS "CustomerContact" varchar(256) NOT NULL DEFAULT '',
                ADD COLUMN IF NOT EXISTS "BillerReference" varchar(128) NULL,
                ADD COLUMN IF NOT EXISTS "FailureReason" varchar(512) NULL;

            CREATE INDEX IF NOT EXISTS
                "IX_payment_core_payments_BillerCode_CreatedAt"
            ON payment_core_payments ("BillerCode", "CreatedAt");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_payment_core_payments_BillerCode_CreatedAt";

            ALTER TABLE payment_core_payments
                DROP COLUMN IF EXISTS "FailureReason",
                DROP COLUMN IF EXISTS "BillerReference",
                DROP COLUMN IF EXISTS "CustomerContact",
                DROP COLUMN IF EXISTS "FeeAmount",
                DROP COLUMN IF EXISTS "BillerCode",
                DROP COLUMN IF EXISTS "AgentId",
                DROP COLUMN IF EXISTS "ServiceId",
                DROP COLUMN IF EXISTS "BillerId",
                DROP COLUMN IF EXISTS "CustomerId";
            """);
    }
}
