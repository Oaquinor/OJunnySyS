using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ElectronicFiscalDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ElectronicFiscalDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    SaleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    DocumentType = table.Column<string>(type: "varchar(2)", maxLength: 2, nullable: false),
                    ENcf = table.Column<string>(type: "varchar(13)", maxLength: 13, nullable: false),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UnsignedXml = table.Column<string>(type: "longtext", nullable: false),
                    SignedXml = table.Column<string>(type: "longtext", nullable: true),
                    TrackId = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    Environment = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ResponseCode = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true),
                    ResponseMessage = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    SubmissionAttempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicFiscalDocuments", x => x.Id);
                    table.UniqueConstraint("AK_ElectronicFiscalDocuments_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_ElectronicFiscalDocuments_Sales_TenantId_SaleId",
                        columns: x => new { x.TenantId, x.SaleId },
                        principalTable: "Sales",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicFiscalDocuments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_ENcf",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "ENcf" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_SaleId",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "SaleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalDocuments_TenantId_Status_SubmittedAtUtc",
                table: "ElectronicFiscalDocuments",
                columns: new[] { "TenantId", "Status", "SubmittedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ElectronicFiscalDocuments");
        }
    }
}
