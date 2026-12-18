using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayLink.API.PaymentCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDurableNotificationsAndReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notification_delivery",
                columns: table => new
                {
                    PaymentReference = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Channel = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_delivery", x => new { x.PaymentReference, x.Channel });
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_report",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillerCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    DifferencesJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reconciliation_report", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notification_delivery_UpdatedAt",
                table: "notification_delivery",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_report_BillerCode_Day",
                table: "reconciliation_report",
                columns: new[] { "BillerCode", "Day" });

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_report_CreatedAt",
                table: "reconciliation_report",
                column: "CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notification_delivery");

            migrationBuilder.DropTable(
                name: "reconciliation_report");
        }
    }
}
