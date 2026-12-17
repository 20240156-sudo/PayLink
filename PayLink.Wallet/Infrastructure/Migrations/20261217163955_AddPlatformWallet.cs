using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayLink.Wallet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformWallet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "wallet",
                columns: new[] { "Id", "AgentId", "Currency", "CustomerId", "OwnerType" },
                values: new object[] { new Guid("a0000000-0000-0000-0000-000000000001"), null, "EGP", null, "Platform" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "wallet",
                keyColumn: "Id",
                keyValue: new Guid("a0000000-0000-0000-0000-000000000001"));
        }
    }
}
