using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ElectronicFiscalProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ElectronicFiscalProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Environment = table.Column<int>(type: "int", nullable: false),
                    EncryptedCertificate = table.Column<string>(type: "longtext", nullable: false),
                    EncryptedCertificatePassword = table.Column<string>(type: "varchar(4096)", maxLength: 4096, nullable: false),
                    CertificateThumbprint = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    CertificateExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    ProductionAuthorized = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicFiscalProfiles", x => x.Id);
                    table.UniqueConstraint("AK_ElectronicFiscalProfiles_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_ElectronicFiscalProfiles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalProfiles_TenantId",
                table: "ElectronicFiscalProfiles",
                column: "TenantId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ElectronicFiscalProfiles");
        }
    }
}
