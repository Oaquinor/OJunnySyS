using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ElectronicFiscalCertificationAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ElectronicFiscalCertificationAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    ScenarioName = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    DocumentType = table.Column<string>(type: "varchar(2)", maxLength: 2, nullable: false),
                    XmlSha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    SubmittedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    TrackId = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    ResponseCode = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true),
                    ResponseMessage = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    SubmissionAttempts = table.Column<int>(type: "int", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    LastCheckedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicFiscalCertificationAttempts", x => x.Id);
                    table.UniqueConstraint("AK_ElectronicFiscalCertificationAttempts_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_ElectronicFiscalCertificationAttempts_AspNetUsers_SubmittedB~",
                        column: x => x.SubmittedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicFiscalCertificationAttempts_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalCertificationAttempts_SubmittedByUserId",
                table: "ElectronicFiscalCertificationAttempts",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalCertificationAttempts_TenantId_CreatedAtUtc",
                table: "ElectronicFiscalCertificationAttempts",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalCertificationAttempts_TenantId_TrackId",
                table: "ElectronicFiscalCertificationAttempts",
                columns: new[] { "TenantId", "TrackId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ElectronicFiscalCertificationAttempts");
        }
    }
}
