using Microsoft.EntityFrameworkCore.Migrations;

namespace OJunnySyS.Infrastructure.Persistence.Migrations;

public partial class DamagedSaleReturns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<bool>("IsDamaged", "SaleReturnLines", type: "tinyint(1)",
            nullable: false, defaultValue: false);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("IsDamaged", "SaleReturnLines");
}
