using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosRegisterReceiptDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReceiptBusinessAddress",
                table: "PosRegisters",
                type: "varchar(240)",
                maxLength: 240,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptBusinessPhone",
                table: "PosRegisters",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptFooter",
                table: "PosRegisters",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptHeader",
                table: "PosRegisters",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptLegalName",
                table: "PosRegisters",
                type: "varchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptTaxIdentifier",
                table: "PosRegisters",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReceiptBusinessAddress",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptBusinessPhone",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptFooter",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptHeader",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptLegalName",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "ReceiptTaxIdentifier",
                table: "PosRegisters");
        }
    }
}
