using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DgiiIncomingFiscalDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReceivedElectronicFiscalDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    DocumentType = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false),
                    IssuerRnc = table.Column<string>(type: "varchar(11)", maxLength: 11, nullable: false),
                    BuyerRnc = table.Column<string>(type: "varchar(11)", maxLength: 11, nullable: false),
                    ElectronicNcf = table.Column<string>(type: "varchar(13)", maxLength: 13, nullable: false),
                    CommercialState = table.Column<int>(type: "int", nullable: true),
                    XmlSha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    SignedXml = table.Column<string>(type: "longtext", nullable: false),
                    SignedAcknowledgementXml = table.Column<string>(type: "longtext", nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReceivedElectronicFiscalDocuments", x => x.Id);
                    table.UniqueConstraint("AK_ReceivedElectronicFiscalDocuments_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_ReceivedElectronicFiscalDocuments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ReceivedElectronicFiscalDocuments_TenantId_DocumentType_Issu~",
                table: "ReceivedElectronicFiscalDocuments",
                columns: new[] { "TenantId", "DocumentType", "IssuerRnc", "ElectronicNcf", "ReceivedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReceivedElectronicFiscalDocuments_TenantId_XmlSha256",
                table: "ReceivedElectronicFiscalDocuments",
                columns: new[] { "TenantId", "XmlSha256" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReceivedElectronicFiscalDocuments");
        }
    }
}
