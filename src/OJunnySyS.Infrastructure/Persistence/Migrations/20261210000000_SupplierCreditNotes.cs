using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplierCreditNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_SupplierInvoiceLines_TenantId_SupplierInvoiceId_Id",
                table: "SupplierInvoiceLines",
                columns: new[] { "TenantId", "SupplierInvoiceId", "Id" });

            migrationBuilder.CreateTable(
                name: "SupplierCreditNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierInvoiceId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PurchaseOrderNumber = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    SupplierId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierName = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: false),
                    InvoiceNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    CreditNoteNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    IssuedOn = table.Column<DateTime>(type: "date", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "char(36)", nullable: false),
                    RequestFingerprint = table.Column<string>(type: "varchar(12000)", maxLength: 12000, nullable: false),
                    Reference = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: true),
                    Subtotal = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierCreditNotes", x => x.Id);
                    table.UniqueConstraint("AK_SupplierCreditNotes_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey("FK_SupplierCreditNotes_Invoices", x => new { x.TenantId, x.SupplierInvoiceId }, "SupplierInvoices", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_SupplierCreditNotes_Suppliers", x => new { x.TenantId, x.SupplierId }, "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_SupplierCreditNotes_Tenants", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
                }).Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SupplierCreditNoteLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierCreditNoteId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierInvoiceId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierInvoiceLineId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PurchaseOrderLineId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ProductId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Sku = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    ProductName = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierCreditNoteLines", x => x.Id);
                    table.ForeignKey("FK_SupplierCreditNoteLines_Notes", x => new { x.TenantId, x.SupplierCreditNoteId }, "SupplierCreditNotes", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Cascade);
                    table.ForeignKey("FK_SupplierCreditNoteLines_InvoiceLines", x => new { x.TenantId, x.SupplierInvoiceId, x.SupplierInvoiceLineId }, "SupplierInvoiceLines", new[] { "TenantId", "SupplierInvoiceId", "Id" }, onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_SupplierCreditNoteLines_PurchaseLines", x => new { x.TenantId, x.PurchaseOrderLineId }, "PurchaseOrderLines", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                    table.ForeignKey("FK_SupplierCreditNoteLines_Products", x => new { x.TenantId, x.ProductId }, "Products", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                }).Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex("IX_SupplierCreditNoteLines_TenantId_SupplierCreditNoteId", "SupplierCreditNoteLines", new[] { "TenantId", "SupplierCreditNoteId" });
            migrationBuilder.CreateIndex("IX_SupplierCreditNoteLines_TenantId_SupplierInvoiceLineId", "SupplierCreditNoteLines", new[] { "TenantId", "SupplierInvoiceLineId" });
            migrationBuilder.CreateIndex("IX_SCNL_Tenant_InvoiceLine", "SupplierCreditNoteLines", new[] { "TenantId", "SupplierInvoiceId", "SupplierInvoiceLineId" });
            migrationBuilder.CreateIndex("IX_SupplierCreditNoteLines_TenantId_PurchaseOrderLineId", "SupplierCreditNoteLines", new[] { "TenantId", "PurchaseOrderLineId" });
            migrationBuilder.CreateIndex("IX_SupplierCreditNoteLines_TenantId_ProductId", "SupplierCreditNoteLines", new[] { "TenantId", "ProductId" });
            migrationBuilder.CreateIndex("IX_SupplierCreditNotes_TenantId_IdempotencyKey", "SupplierCreditNotes", new[] { "TenantId", "IdempotencyKey" }, unique: true);
            migrationBuilder.CreateIndex("IX_SupplierCreditNotes_TenantId_SupplierId_CreditNoteNumber", "SupplierCreditNotes", new[] { "TenantId", "SupplierId", "CreditNoteNumber" }, unique: true);
            migrationBuilder.CreateIndex("IX_SupplierCreditNotes_TenantId_SupplierInvoiceId_IssuedOn", "SupplierCreditNotes", new[] { "TenantId", "SupplierInvoiceId", "IssuedOn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "SupplierCreditNoteLines");
            migrationBuilder.DropTable(name: "SupplierCreditNotes");
            migrationBuilder.DropUniqueConstraint(
                name: "AK_SupplierInvoiceLines_TenantId_SupplierInvoiceId_Id",
                table: "SupplierInvoiceLines");
        }
    }
}
