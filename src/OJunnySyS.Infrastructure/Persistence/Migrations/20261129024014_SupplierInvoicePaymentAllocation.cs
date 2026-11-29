using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplierInvoicePaymentAllocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_PurchaseOrders_PurchaseOrderId",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_PurchaseOrderId",
                table: "SupplierPayments");

            migrationBuilder.AddColumn<Guid>(
                name: "SupplierInvoiceId",
                table: "SupplierPayments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_TenantId_SupplierInvoiceId",
                table: "SupplierPayments",
                columns: new[] { "TenantId", "SupplierInvoiceId" });

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_PurchaseOrders_TenantId_PurchaseOrderId",
                table: "SupplierPayments",
                columns: new[] { "TenantId", "PurchaseOrderId" },
                principalTable: "PurchaseOrders",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_SupplierInvoices_TenantId_SupplierInvoiceId",
                table: "SupplierPayments",
                columns: new[] { "TenantId", "SupplierInvoiceId" },
                principalTable: "SupplierInvoices",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_PurchaseOrders_TenantId_PurchaseOrderId",
                table: "SupplierPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_SupplierInvoices_TenantId_SupplierInvoiceId",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_TenantId_SupplierInvoiceId",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "SupplierInvoiceId",
                table: "SupplierPayments");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_PurchaseOrderId",
                table: "SupplierPayments",
                column: "PurchaseOrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_PurchaseOrders_PurchaseOrderId",
                table: "SupplierPayments",
                column: "PurchaseOrderId",
                principalTable: "PurchaseOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
