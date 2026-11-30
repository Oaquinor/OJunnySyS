using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosTerminalDocumentNumbering : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CashExpenseNextNumber",
                table: "PosRegisters",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "CashExpenseNumberPrefix",
                table: "PosRegisters",
                type: "varchar(48)",
                maxLength: 48,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "CashReceiptNextNumber",
                table: "PosRegisters",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "CashReceiptNumberPrefix",
                table: "PosRegisters",
                type: "varchar(48)",
                maxLength: 48,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "NumberWidth",
                table: "PosRegisters",
                type: "int",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<long>(
                name: "ReturnNextNumber",
                table: "PosRegisters",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "ReturnNumberPrefix",
                table: "PosRegisters",
                type: "varchar(48)",
                maxLength: 48,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "SaleNextNumber",
                table: "PosRegisters",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "SaleNumberPrefix",
                table: "PosRegisters",
                type: "varchar(48)",
                maxLength: 48,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Number",
                table: "CustomerReceipts",
                type: "varchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Number",
                table: "CashMovements",
                type: "varchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("UPDATE PosRegisters SET SaleNumberPrefix = CONCAT('V-', Code, '-'), ReturnNumberPrefix = CONCAT('NC-', Code, '-'), CashReceiptNumberPrefix = CONCAT('RC-', Code, '-'), CashExpenseNumberPrefix = CONCAT('G-', Code, '-');");
            migrationBuilder.Sql("UPDATE CustomerReceipts SET Number = CONCAT('RC-', REPLACE(Id, '-', '')) WHERE Number = ''; ");
            migrationBuilder.Sql("UPDATE CashMovements SET Number = CONCAT('CM-', REPLACE(Id, '-', '')) WHERE Number = ''; ");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReceipts_TenantId_Number",
                table: "CustomerReceipts",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_TenantId_Number",
                table: "CashMovements",
                columns: new[] { "TenantId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerReceipts_TenantId_Number",
                table: "CustomerReceipts");

            migrationBuilder.DropIndex(
                name: "IX_CashMovements_TenantId_Number",
                table: "CashMovements");

            migrationBuilder.DropColumn(
                name: "CashExpenseNextNumber",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "CashExpenseNumberPrefix",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "CashReceiptNextNumber",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "CashReceiptNumberPrefix",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "NumberWidth",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReturnNextNumber",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReturnNumberPrefix",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "SaleNextNumber",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "SaleNumberPrefix",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "CustomerReceipts");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "CashMovements");
        }
    }
}
