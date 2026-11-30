using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaperNcfDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FiscalNcf",
                table: "Sales",
                type: "varchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FiscalNcfType",
                table: "Sales",
                type: "varchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FiscalNcf",
                table: "SaleReturns",
                type: "varchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModifiedFiscalNcf",
                table: "SaleReturns",
                type: "varchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sales_TenantId_FiscalNcf",
                table: "Sales",
                columns: new[] { "TenantId", "FiscalNcf" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_TenantId_FiscalNcf",
                table: "SaleReturns",
                columns: new[] { "TenantId", "FiscalNcf" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Sales_TenantId_FiscalNcf",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "IX_SaleReturns_TenantId_FiscalNcf",
                table: "SaleReturns");

            migrationBuilder.DropColumn(
                name: "FiscalNcf",
                table: "Sales");

            migrationBuilder.DropColumn(
                name: "FiscalNcfType",
                table: "Sales");

            migrationBuilder.DropColumn(
                name: "FiscalNcf",
                table: "SaleReturns");

            migrationBuilder.DropColumn(
                name: "ModifiedFiscalNcf",
                table: "SaleReturns");
        }
    }
}
