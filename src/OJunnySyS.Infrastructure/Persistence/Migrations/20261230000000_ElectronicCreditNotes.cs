using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ElectronicCreditNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ElectronicFiscalDocuments_Sales_TenantId_SaleId",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_SaleId",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.AddColumn<Guid>(
                name: "SaleReturnId",
                table: "ElectronicFiscalDocuments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_SaleId",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "SaleId" });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_SaleReturnId",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "SaleReturnId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ElectronicFiscalDocuments_SaleReturns_TenantId_SaleReturnId",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "SaleReturnId" },
                principalTable: "SaleReturns",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ElectronicFiscalDocuments_Sales_TenantId_SaleId",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "SaleId" },
                principalTable: "Sales",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ElectronicFiscalDocuments_Sales_TenantId_SaleId",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.DropForeignKey(
                name: "FK_ElectronicFiscalDocuments_SaleReturns_TenantId_SaleReturnId",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_SaleId",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_SaleReturnId",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.DropColumn(
                name: "SaleReturnId",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_SaleId",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "SaleId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ElectronicFiscalDocuments_Sales_TenantId_SaleId",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "SaleId" },
                principalTable: "Sales",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
