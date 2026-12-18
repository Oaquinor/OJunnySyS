using Microsoft.EntityFrameworkCore.Migrations;

namespace OJunnySyS.Infrastructure.Persistence.Migrations;

public partial class ReceiptCashReceived : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<decimal>("CashReceived", "SalePayments", type: "decimal(14,2)",
            precision: 14, scale: 2, nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("CashReceived", "SalePayments");
}
