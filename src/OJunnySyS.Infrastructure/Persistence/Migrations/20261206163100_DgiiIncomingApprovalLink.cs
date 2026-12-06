using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DgiiIncomingApprovalLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedIssuedDocumentId",
                table: "ReceivedElectronicFiscalDocuments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReceivedElectronicFiscalDocuments_TenantId_RelatedIssuedDocu~",
                table: "ReceivedElectronicFiscalDocuments",
                columns: new[] { "TenantId", "RelatedIssuedDocumentId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ReceivedElectronicFiscalDocuments_ElectronicFiscalDocuments_~",
                table: "ReceivedElectronicFiscalDocuments",
                columns: new[] { "TenantId", "RelatedIssuedDocumentId" },
                principalTable: "ElectronicFiscalDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ReceivedElectronicFiscalDocuments_ElectronicFiscalDocuments_~",
                table: "ReceivedElectronicFiscalDocuments");

            migrationBuilder.DropIndex(
                name: "IX_ReceivedElectronicFiscalDocuments_TenantId_RelatedIssuedDocu~",
                table: "ReceivedElectronicFiscalDocuments");

            migrationBuilder.DropColumn(
                name: "RelatedIssuedDocumentId",
                table: "ReceivedElectronicFiscalDocuments");
        }
    }
}
