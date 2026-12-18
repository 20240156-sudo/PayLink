using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayLink.API.PaymentCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentStatusHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "payment_core_status_history",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ChangedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_core_status_history", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payment_core_status_history_payment_core_payment_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "payment_core_payment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_payment_core_payment_BillerReference",
                table: "payment_core_payment",
                column: "BillerReference");

            migrationBuilder.CreateIndex(
                name: "IX_payment_core_status_history_PaymentId_ChangedAt_Id",
                table: "payment_core_status_history",
                columns: new[] { "PaymentId", "ChangedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "payment_core_status_history");

            migrationBuilder.DropIndex(
                name: "IX_payment_core_payment_BillerReference",
                table: "payment_core_payment");
        }
    }
}
