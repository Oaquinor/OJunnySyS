using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AttachmentLegalHold : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsUnderLegalHold",
                table: "SupplierInvoiceAttachments",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LegalHoldPlacedAtUtc",
                table: "SupplierInvoiceAttachments",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LegalHoldPlacedByUserId",
                table: "SupplierInvoiceAttachments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalHoldReason",
                table: "SupplierInvoiceAttachments",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalHoldReleaseReason",
                table: "SupplierInvoiceAttachments",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LegalHoldReleasedAtUtc",
                table: "SupplierInvoiceAttachments",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LegalHoldReleasedByUserId",
                table: "SupplierInvoiceAttachments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                table: "SupplierInvoiceAttachments",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<bool>(
                name: "IsUnderLegalHold",
                table: "ExpenseApprovalAttachments",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LegalHoldPlacedAtUtc",
                table: "ExpenseApprovalAttachments",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LegalHoldPlacedByUserId",
                table: "ExpenseApprovalAttachments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalHoldReason",
                table: "ExpenseApprovalAttachments",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalHoldReleaseReason",
                table: "ExpenseApprovalAttachments",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LegalHoldReleasedAtUtc",
                table: "ExpenseApprovalAttachments",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LegalHoldReleasedByUserId",
                table: "ExpenseApprovalAttachments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                table: "ExpenseApprovalAttachments",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsUnderLegalHold",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldPlacedAtUtc",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldPlacedByUserId",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReason",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReleaseReason",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReleasedAtUtc",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReleasedByUserId",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "SupplierInvoiceAttachments");

            migrationBuilder.DropColumn(
                name: "IsUnderLegalHold",
                table: "ExpenseApprovalAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldPlacedAtUtc",
                table: "ExpenseApprovalAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldPlacedByUserId",
                table: "ExpenseApprovalAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReason",
                table: "ExpenseApprovalAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReleaseReason",
                table: "ExpenseApprovalAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReleasedAtUtc",
                table: "ExpenseApprovalAttachments");

            migrationBuilder.DropColumn(
                name: "LegalHoldReleasedByUserId",
                table: "ExpenseApprovalAttachments");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "ExpenseApprovalAttachments");
        }
    }
}
