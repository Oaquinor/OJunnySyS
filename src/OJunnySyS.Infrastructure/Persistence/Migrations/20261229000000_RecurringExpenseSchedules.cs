using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecurringExpenseSchedules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecurringExpenseSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Name = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "varchar(240)", maxLength: 240, nullable: false),
                    SupplierId = table.Column<Guid>(type: "char(36)", nullable: true),
                    TaxProfileId = table.Column<Guid>(type: "char(36)", nullable: true),
                    Subtotal = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    ExpenseAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PaymentMethodId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CostCenterId = table.Column<Guid>(type: "char(36)", nullable: true),
                    Recurrence = table.Column<int>(type: "int", nullable: false),
                    StartsOn = table.Column<DateTime>(type: "date", nullable: false),
                    EndsOn = table.Column<DateTime>(type: "date", nullable: true),
                    NextDueOn = table.Column<DateTime>(type: "date", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringExpenseSchedules", x => x.Id);
                    table.UniqueConstraint("AK_RecurringExpenseSchedules_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_ChartAccounts_TenantId_ExpenseAcco~",
                        columns: x => new { x.TenantId, x.ExpenseAccountId },
                        principalTable: "ChartAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_CostCenters_TenantId_CostCenterId",
                        columns: x => new { x.TenantId, x.CostCenterId },
                        principalTable: "CostCenters",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_Suppliers_TenantId_SupplierId",
                        columns: x => new { x.TenantId, x.SupplierId },
                        principalTable: "Suppliers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_TaxProfiles_TenantId_TaxProfileId",
                        columns: x => new { x.TenantId, x.TaxProfileId },
                        principalTable: "TaxProfiles",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_TenantPaymentMethods_TenantId_Paym~",
                        columns: x => new { x.TenantId, x.PaymentMethodId },
                        principalTable: "TenantPaymentMethods",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseSchedules_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RecurringExpenseOccurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    DueOn = table.Column<DateTime>(type: "date", nullable: false),
                    ResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    Resolution = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: true),
                    ExpenseId = table.Column<Guid>(type: "char(36)", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringExpenseOccurrences", x => x.Id);
                    table.UniqueConstraint("AK_RecurringExpenseOccurrences_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_RecurringExpenseOccurrences_Expenses_TenantId_ExpenseId",
                        columns: x => new { x.TenantId, x.ExpenseId },
                        principalTable: "Expenses",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseOccurrences_RecurringExpenseSchedules_Tenant~",
                        columns: x => new { x.TenantId, x.ScheduleId },
                        principalTable: "RecurringExpenseSchedules",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringExpenseOccurrences_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseOccurrences_TenantId_ExpenseId",
                table: "RecurringExpenseOccurrences",
                columns: new[] { "TenantId", "ExpenseId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseOccurrences_TenantId_ResolvedAtUtc_DueOn",
                table: "RecurringExpenseOccurrences",
                columns: new[] { "TenantId", "ResolvedAtUtc", "DueOn" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseOccurrences_TenantId_ScheduleId_DueOn",
                table: "RecurringExpenseOccurrences",
                columns: new[] { "TenantId", "ScheduleId", "DueOn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_TenantId_CostCenterId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "TenantId", "CostCenterId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_TenantId_ExpenseAccountId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "TenantId", "ExpenseAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_TenantId_IsActive_NextDueOn",
                table: "RecurringExpenseSchedules",
                columns: new[] { "TenantId", "IsActive", "NextDueOn" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_TenantId_PaymentMethodId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "TenantId", "PaymentMethodId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_TenantId_SupplierId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "TenantId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenseSchedules_TenantId_TaxProfileId",
                table: "RecurringExpenseSchedules",
                columns: new[] { "TenantId", "TaxProfileId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecurringExpenseOccurrences");

            migrationBuilder.DropTable(
                name: "RecurringExpenseSchedules");
        }
    }
}
