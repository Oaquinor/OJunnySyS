using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountingPeriodControls : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountingPeriodControls",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "date", nullable: false),
                    IsClosed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ClosedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    CloseReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    ReopenedByUserId = table.Column<Guid>(type: "char(36)", nullable: true),
                    ReopenedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    ReopenReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountingPeriodControls", x => x.Id);
                    table.UniqueConstraint("AK_AccountingPeriodControls_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_AccountingPeriodControls_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingPeriodControls_TenantId_PeriodStart",
                table: "AccountingPeriodControls",
                columns: new[] { "TenantId", "PeriodStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountingPeriodControls");
        }
    }
}
