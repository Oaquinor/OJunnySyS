using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplierCreditApplications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AppliedToInvoiceAmount",
                table: "SupplierCreditNotes",
                type: "decimal(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnappliedAmount",
                table: "SupplierCreditNotes",
                type: "decimal(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql("UPDATE SupplierCreditNotes SET AppliedToInvoiceAmount = Total WHERE AppliedToInvoiceAmount = 0 AND Total > 0");

            migrationBuilder.CreateTable(
                name: "SupplierCreditApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierCreditNoteId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierInvoiceId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    AppliedOn = table.Column<DateTime>(type: "date", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "char(36)", nullable: false),
                    RequestFingerprint = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierCreditApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierCreditApplications_SupplierCreditNotes_TenantId_Supp~",
                        columns: x => new { x.TenantId, x.SupplierCreditNoteId },
                        principalTable: "SupplierCreditNotes",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierCreditApplications_SupplierInvoices_TenantId_Supplie~",
                        columns: x => new { x.TenantId, x.SupplierInvoiceId },
                        principalTable: "SupplierInvoices",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierCreditApplications_Suppliers_TenantId_SupplierId",
                        columns: x => new { x.TenantId, x.SupplierId },
                        principalTable: "Suppliers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierCreditApplications_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierCreditApplications_TenantId_IdempotencyKey",
                table: "SupplierCreditApplications",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierCreditApplications_TenantId_SupplierCreditNoteId",
                table: "SupplierCreditApplications",
                columns: new[] { "TenantId", "SupplierCreditNoteId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierCreditApplications_TenantId_SupplierId",
                table: "SupplierCreditApplications",
                columns: new[] { "TenantId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierCreditApplications_TenantId_SupplierInvoiceId",
                table: "SupplierCreditApplications",
                columns: new[] { "TenantId", "SupplierInvoiceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplierCreditApplications");

            migrationBuilder.DropColumn(
                name: "AppliedToInvoiceAmount",
                table: "SupplierCreditNotes");

            migrationBuilder.DropColumn(
                name: "UnappliedAmount",
                table: "SupplierCreditNotes");
        }
    }
}
