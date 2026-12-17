using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PayLink.Wallet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_log", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "biller",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ProtocolType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_biller", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "biller_service",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SupportsInquiry = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    MinAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    MaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RequiredFields = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_biller_service", x => x.Id);
                    table.ForeignKey(
                        name: "FK_biller_service_biller_BillerId",
                        column: x => x.BillerId,
                        principalTable: "biller",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "biller",
                columns: new[] { "Id", "Code", "IsActive", "Name", "ProtocolType" },
                values: new object[,]
                {
                    { new Guid("b0000000-0000-0000-0000-000000000001"), "ELECTROCO", true, "ElectroCo", "REST" },
                    { new Guid("b0000000-0000-0000-0000-000000000002"), "AQUACO", true, "AquaCo", "SOAP" },
                    { new Guid("b0000000-0000-0000-0000-000000000003"), "TOPUPNET", true, "TopUpNet", "REST" }
                });

            migrationBuilder.InsertData(
                table: "biller_service",
                columns: new[] { "Id", "BillerId", "Category", "IsActive", "MaxAmount", "MinAmount", "Name", "RequiredFields", "SupportsInquiry" },
                values: new object[,]
                {
                    { new Guid("5e000000-0000-0000-0000-000000000001"), new Guid("b0000000-0000-0000-0000-000000000001"), "Electricity", true, 10000m, 5m, "Electricity bill", "meterNumber", true },
                    { new Guid("5e000000-0000-0000-0000-000000000002"), new Guid("b0000000-0000-0000-0000-000000000002"), "Water", true, 10000m, 5m, "Water bill", "accountNumber", true },
                    { new Guid("5e000000-0000-0000-0000-000000000003"), new Guid("b0000000-0000-0000-0000-000000000003"), "MobileTopUp", true, 1000m, 5m, "Mobile top-up", "mobileNumber", false },
                    { new Guid("5e000000-0000-0000-0000-000000000004"), new Guid("b0000000-0000-0000-0000-000000000003"), "Internet", true, 10000m, 5m, "Internet bill", "landlineNumber", true }
                });

            migrationBuilder.CreateIndex(
                name: "IX_audit_log_CreatedAtUtc",
                table: "audit_log",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_biller_Code",
                table: "biller",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_biller_service_BillerId",
                table: "biller_service",
                column: "BillerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "biller_service");

            migrationBuilder.DropTable(
                name: "biller");
        }
    }
}
