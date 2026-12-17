using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayLink.Wallet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                table: "ledger_entry",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ledger_entry_PaymentReference",
                table: "ledger_entry",
                column: "PaymentReference");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ledger_entry_PaymentReference",
                table: "ledger_entry");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                table: "ledger_entry");
        }
    }
}
