using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CostCentersAndRegisterDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DefaultCostCenterId",
                table: "PosRegisters",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CostCenterCode",
                table: "JournalEntryLines",
                type: "varchar(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CostCenterId",
                table: "JournalEntryLines",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CostCenterName",
                table: "JournalEntryLines",
                type: "varchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CostCenters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Code = table.Column<string>(type: "varchar(24)", maxLength: 24, nullable: false),
                    Name = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "varchar(240)", maxLength: 240, nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostCenters", x => x.Id);
                    table.UniqueConstraint("AK_CostCenters_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_CostCenters_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisters_TenantId_DefaultCostCenterId",
                table: "PosRegisters",
                columns: new[] { "TenantId", "DefaultCostCenterId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_TenantId_CostCenterId",
                table: "JournalEntryLines",
                columns: new[] { "TenantId", "CostCenterId" });

            migrationBuilder.CreateIndex(
                name: "IX_CostCenters_TenantId_Code",
                table: "CostCenters",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_CostCenters_TenantId_CostCenterId",
                table: "JournalEntryLines",
                columns: new[] { "TenantId", "CostCenterId" },
                principalTable: "CostCenters",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetAllocations_CostCenters_TenantId_CostCenterId",
                table: "BudgetAllocations",
                columns: new[] { "TenantId", "CostCenterId" },
                principalTable: "CostCenters",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PosRegisters_CostCenters_TenantId_DefaultCostCenterId",
                table: "PosRegisters",
                columns: new[] { "TenantId", "DefaultCostCenterId" },
                principalTable: "CostCenters",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_CostCenters_TenantId_CostCenterId",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetAllocations_CostCenters_TenantId_CostCenterId",
                table: "BudgetAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_PosRegisters_CostCenters_TenantId_DefaultCostCenterId",
                table: "PosRegisters");

            migrationBuilder.DropTable(
                name: "CostCenters");

            migrationBuilder.DropIndex(
                name: "IX_PosRegisters_TenantId_DefaultCostCenterId",
                table: "PosRegisters");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_TenantId_CostCenterId",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "DefaultCostCenterId",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "CostCenterCode",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "CostCenterId",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "CostCenterName",
                table: "JournalEntryLines");
        }
    }
}
