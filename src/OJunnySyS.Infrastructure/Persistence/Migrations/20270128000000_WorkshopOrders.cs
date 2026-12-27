using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkshopOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ServiceOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    CustomerId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CustomerName = table.Column<string>(type: "longtext", nullable: false),
                    Equipment = table.Column<string>(type: "longtext", nullable: false),
                    Issue = table.Column<string>(type: "longtext", nullable: false),
                    ReceivedBy = table.Column<Guid>(type: "char(36)", nullable: false),
                    Diagnosis = table.Column<string>(type: "longtext", nullable: true),
                    Work = table.Column<string>(type: "longtext", nullable: true),
                    Labor = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    PartsJson = table.Column<string>(type: "longtext", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    AuthorizedBy = table.Column<Guid>(type: "char(36)", nullable: true),
                    AuthorizedAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    Approval = table.Column<string>(type: "longtext", nullable: true),
                    DeliveredBy = table.Column<Guid>(type: "char(36)", nullable: true),
                    DeliveredAt = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    Delivery = table.Column<string>(type: "longtext", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceOrders", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_TenantId_CreatedAtUtc",
                table: "ServiceOrders",
                columns: new[] { "TenantId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceOrders");
        }
    }
}
