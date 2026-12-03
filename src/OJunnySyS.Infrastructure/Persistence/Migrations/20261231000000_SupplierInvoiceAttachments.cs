using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplierInvoiceAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierInvoiceAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    SupplierInvoiceId = table.Column<Guid>(type: "char(36)", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    FileName = table.Column<string>(type: "varchar(180)", maxLength: 180, nullable: false),
                    ContentType = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    SizeBytes = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierInvoiceAttachments", x => x.Id);
                    table.UniqueConstraint("AK_SupplierInvoiceAttachments_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_SupplierInvoiceAttachments_SupplierInvoices_TenantId_Supplie~",
                        columns: x => new { x.TenantId, x.SupplierInvoiceId },
                        principalTable: "SupplierInvoices",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SupplierInvoiceAttachments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SupplierInvoiceAttachmentContents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    AttachmentId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Content = table.Column<byte[]>(type: "longblob", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierInvoiceAttachmentContents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierInvoiceAttachmentContents_SupplierInvoiceAttachments~",
                        columns: x => new { x.TenantId, x.AttachmentId },
                        principalTable: "SupplierInvoiceAttachments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SupplierInvoiceAttachmentContents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierInvoiceAttachmentContents_TenantId_AttachmentId",
                table: "SupplierInvoiceAttachmentContents",
                columns: new[] { "TenantId", "AttachmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierInvoiceAttachments_TenantId_SupplierInvoiceId",
                table: "SupplierInvoiceAttachments",
                columns: new[] { "TenantId", "SupplierInvoiceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplierInvoiceAttachmentContents");

            migrationBuilder.DropTable(
                name: "SupplierInvoiceAttachments");
        }
    }
}
