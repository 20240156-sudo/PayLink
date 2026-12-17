using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayLink.Wallet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UseNetCoForInternet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "biller",
                columns: new[] { "Id", "Code", "IsActive", "Name", "ProtocolType" },
                values: new object[] { new Guid("b0000000-0000-0000-0000-000000000004"), "NETCO", true, "NetCo", "BATCH_CSV" });

            migrationBuilder.UpdateData(
                table: "biller_service",
                keyColumn: "Id",
                keyValue: new Guid("5e000000-0000-0000-0000-000000000004"),
                columns: new[] { "BillerId", "SupportsInquiry" },
                values: new object[] { new Guid("b0000000-0000-0000-0000-000000000004"), false });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "biller",
                keyColumn: "Id",
                keyValue: new Guid("b0000000-0000-0000-0000-000000000004"));

            migrationBuilder.UpdateData(
                table: "biller_service",
                keyColumn: "Id",
                keyValue: new Guid("5e000000-0000-0000-0000-000000000004"),
                columns: new[] { "BillerId", "SupportsInquiry" },
                values: new object[] { new Guid("b0000000-0000-0000-0000-000000000003"), true });
        }
    }
}
