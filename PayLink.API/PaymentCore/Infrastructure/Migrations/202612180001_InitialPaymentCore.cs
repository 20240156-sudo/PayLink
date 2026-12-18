using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PayLink.API.PaymentCore.Infrastructure.Migrations;

[DbContext(typeof(PaymentDbContext))]
[Migration("202612180001_InitialPaymentCore")]
public sealed class InitialPaymentCore : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS payment_core_payments
            (
                "Id" uuid PRIMARY KEY,
                "Amount" numeric(18,2) NOT NULL,
                "Currency" varchar(3) NOT NULL,
                "Status" varchar(30) NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS
                "IX_payment_core_payments_CreatedAt"
            ON payment_core_payments ("CreatedAt");

            CREATE TABLE IF NOT EXISTS payment_idempotency
            (
                "Key" varchar(128) PRIMARY KEY,
                "RequestHash" varchar(64) NOT NULL,
                "PaymentId" uuid NOT NULL,
                "ResponseStatusCode" integer NOT NULL,
                "ResponseBody" text NOT NULL,
                "IsCompleted" boolean NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS
                "IX_payment_idempotency_PaymentId"
            ON payment_idempotency ("PaymentId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS payment_idempotency;
            DROP TABLE IF EXISTS payment_core_payments;
            """);
    }
}
