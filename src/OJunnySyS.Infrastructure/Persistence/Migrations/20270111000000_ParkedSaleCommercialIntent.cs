using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ParkedSaleCommercialIntent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DueDate",
                table: "ParkedSales",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedTotal",
                table: "ParkedSales",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FiscalNcfType",
                table: "ParkedSales",
                type: "varchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IntentSchemaVersion",
                table: "ParkedSales",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PaymentMethod",
                table: "ParkedSales",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PriceListId",
                table: "ParkedSales",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceListName",
                table: "ParkedSales",
                type: "varchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "PriceListRevision",
                table: "ParkedSales",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxRateSnapshot",
                table: "ParkedSaleLines",
                type: "decimal(8,6)",
                precision: 8,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPriceSnapshot",
                table: "ParkedSaleLines",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ParkedSales_TenantId_PriceListId",
                table: "ParkedSales",
                columns: new[] { "TenantId", "PriceListId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ParkedSales_PriceLists_TenantId_PriceListId",
                table: "ParkedSales",
                columns: new[] { "TenantId", "PriceListId" },
                principalTable: "PriceLists",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ParkedSales_PriceLists_TenantId_PriceListId",
                table: "ParkedSales");

            migrationBuilder.DropIndex(
                name: "IX_ParkedSales_TenantId_PriceListId",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "DueDate",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "EstimatedTotal",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "FiscalNcfType",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "IntentSchemaVersion",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "PriceListId",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "PriceListName",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "PriceListRevision",
                table: "ParkedSales");

            migrationBuilder.DropColumn(
                name: "TaxRateSnapshot",
                table: "ParkedSaleLines");

            migrationBuilder.DropColumn(
                name: "UnitPriceSnapshot",
                table: "ParkedSaleLines");
        }
    }
}
