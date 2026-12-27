using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CashReceiptReversal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReversesReceiptId",
                table: "CustomerReceipts",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerReceipts_TenantId_ReversesReceiptId",
                table: "CustomerReceipts",
                columns: new[] { "TenantId", "ReversesReceiptId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerReceipts_TenantId_ReversesReceiptId",
                table: "CustomerReceipts");

            migrationBuilder.DropColumn(
                name: "ReversesReceiptId",
                table: "CustomerReceipts");
        }
    }
}
