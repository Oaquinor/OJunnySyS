using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KardexValuationEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CostedQuantitySnapshot",
                table: "InventoryMovements",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceDocumentId",
                table: "InventoryMovements",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCostSnapshot",
                table: "InventoryMovements",
                type: "decimal(14,4)",
                precision: 14,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValuationAmountSnapshot",
                table: "InventoryMovements",
                type: "decimal(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CostedQuantitySnapshot",
                table: "InventoryMovements");

            migrationBuilder.DropColumn(
                name: "SourceDocumentId",
                table: "InventoryMovements");

            migrationBuilder.DropColumn(
                name: "UnitCostSnapshot",
                table: "InventoryMovements");

            migrationBuilder.DropColumn(
                name: "ValuationAmountSnapshot",
                table: "InventoryMovements");
        }
    }
}
