using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DiningOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DiningOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    TableNumber = table.Column<int>(type: "int", nullable: false),
                    OccupiedTable = table.Column<int>(type: "int", nullable: true),
                    OpenedBy = table.Column<Guid>(type: "char(36)", nullable: false),
                    LinesJson = table.Column<string>(type: "longtext", nullable: false),
                    Total = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Stations = table.Column<int>(type: "int", nullable: false),
                    Ready = table.Column<int>(type: "int", nullable: false),
                    SaleId = table.Column<Guid>(type: "char(36)", nullable: true),
                    ClosedBy = table.Column<Guid>(type: "char(36)", nullable: true),
                    Cancellation = table.Column<string>(type: "varchar(180)", maxLength: 180, nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiningOrders", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DiningOrders_TenantId_OccupiedTable",
                table: "DiningOrders",
                columns: new[] { "TenantId", "OccupiedTable" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiningOrders_TenantId_SaleId",
                table: "DiningOrders",
                columns: new[] { "TenantId", "SaleId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DiningOrders");
        }
    }
}
