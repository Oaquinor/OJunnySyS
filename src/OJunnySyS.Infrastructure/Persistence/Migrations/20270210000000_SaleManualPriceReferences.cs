using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace OJunnySyS.Infrastructure.Persistence.Migrations;
[DbContext(typeof(StoreDbContext))]
[Migration("20270210000000_SaleManualPriceReferences")]
public sealed class SaleManualPriceReferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>("CatalogUnitPrice", "SaleLine", type: "decimal(12,2)", precision: 12, scale: 2, nullable: true);
        migrationBuilder.AddColumn<string>("ManualPriceReason", "SaleLine", type: "varchar(300)", maxLength: 300, nullable: true);
        migrationBuilder.AddColumn<string>("ManualPriceCurrency", "SaleLine", type: "varchar(3)", maxLength: 3, nullable: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("ManualPriceCurrency", "SaleLine");
        migrationBuilder.DropColumn("ManualPriceReason", "SaleLine");
        migrationBuilder.DropColumn("CatalogUnitPrice", "SaleLine");
    }
}
