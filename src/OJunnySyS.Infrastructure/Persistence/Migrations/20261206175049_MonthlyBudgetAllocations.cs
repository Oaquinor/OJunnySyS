using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MonthlyBudgetAllocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BudgetAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "date", nullable: false),
                    AccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                    AccountCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    AccountName = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    CostCenterId = table.Column<Guid>(type: "char(36)", nullable: true),
                    CostCenterCode = table.Column<string>(type: "varchar(24)", maxLength: 24, nullable: true),
                    CostCenterName = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    ScopeKey = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    PlannedAmount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BudgetAllocations", x => x.Id);
                    table.UniqueConstraint("AK_BudgetAllocations_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_BudgetAllocations_ChartAccounts_TenantId_AccountId",
                        columns: x => new { x.TenantId, x.AccountId },
                        principalTable: "ChartAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BudgetAllocations_CostCenters_TenantId_CostCenterId",
                        columns: x => new { x.TenantId, x.CostCenterId },
                        principalTable: "CostCenters",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BudgetAllocations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetAllocations_TenantId_AccountId",
                table: "BudgetAllocations",
                columns: new[] { "TenantId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetAllocations_TenantId_CostCenterId",
                table: "BudgetAllocations",
                columns: new[] { "TenantId", "CostCenterId" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetAllocations_TenantId_PeriodStart_AccountId_ScopeKey",
                table: "BudgetAllocations",
                columns: new[] { "TenantId", "PeriodStart", "AccountId", "ScopeKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BudgetAllocations_TenantId_PeriodStart_CostCenterId",
                table: "BudgetAllocations",
                columns: new[] { "TenantId", "PeriodStart", "CostCenterId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BudgetAllocations");
        }
    }
}
