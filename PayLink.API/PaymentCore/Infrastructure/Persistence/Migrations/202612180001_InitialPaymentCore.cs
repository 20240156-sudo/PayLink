using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PayLink.API.PaymentCore.Infrastructure.Persistence;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PaymentCoreDbContext))]
[Migration("202612180001_InitialPaymentCore")]
public sealed partial class InitialPaymentCore : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "payment_core_payment",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                ServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                BillerCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                FeeAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                BillerReference = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            }, constraints: table => table.PrimaryKey("PK_payment_core_payment", x => x.Id));

        migrationBuilder.CreateIndex(name: "IX_payment_core_payment_BillerCode_CreatedAt", table: "payment_core_payment", columns: new[] { "BillerCode", "CreatedAt" });
        migrationBuilder.CreateIndex(name: "IX_payment_core_payment_CustomerId_CreatedAt", table: "payment_core_payment", columns: new[] { "CustomerId", "CreatedAt" });
        migrationBuilder.CreateIndex(name: "IX_payment_core_payment_ServiceId", table: "payment_core_payment", column: "ServiceId");

        migrationBuilder.CreateTable(
            name: "payment_core_idempotency",
            columns: table => new
            {
                Key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                RequestHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                ResponseStatusCode = table.Column<int>(type: "integer", nullable: false),
                ResponseBody = table.Column<string>(type: "text", nullable: false),
                IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            }, constraints: table => table.PrimaryKey("PK_payment_core_idempotency", x => x.Key));
        migrationBuilder.CreateIndex(name: "IX_payment_core_idempotency_CreatedAt", table: "payment_core_idempotency", column: "CreatedAt");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "payment_core_idempotency");
        migrationBuilder.DropTable(name: "payment_core_payment");
    }
}
