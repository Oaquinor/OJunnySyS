using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosTerminalReceiptLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ReceiptLayoutCompactLineSpacing",
                table: "PosRegisters",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptLayoutDesign",
                table: "PosRegisters",
                type: "varchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptLayoutFontFamily",
                table: "PosRegisters",
                type: "varchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReceiptLayoutFontSize",
                table: "PosRegisters",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReceiptLayoutMarginLeftMm",
                table: "PosRegisters",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReceiptLayoutMarginRightMm",
                table: "PosRegisters",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReceiptLayoutPaperWidthMm",
                table: "PosRegisters",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReceiptLayoutShowCustomer",
                table: "PosRegisters",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReceiptLayoutShowLineTotals",
                table: "PosRegisters",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReceiptLayoutShowSku",
                table: "PosRegisters",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReceiptLayoutShowTax",
                table: "PosRegisters",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReceiptLayoutShowUnitPrice",
                table: "PosRegisters",
                type: "tinyint(1)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReceiptLayoutCompactLineSpacing",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutDesign",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutFontFamily",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutFontSize",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutMarginLeftMm",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutMarginRightMm",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutPaperWidthMm",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutShowCustomer",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutShowLineTotals",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutShowSku",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutShowTax",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLayoutShowUnitPrice",
                table: "PosRegisters");
        }
    }
}
