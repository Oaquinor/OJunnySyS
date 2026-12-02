using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaidOperatingExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_CashSessions_TenantId_Id",
                table: "CashSessions",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "Expenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "char(36)", nullable: false),
                    Number = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    IssuedOn = table.Column<DateTime>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "varchar(240)", maxLength: 240, nullable: false),
                    SupplierId = table.Column<Guid>(type: "char(36)", nullable: true),
                    SupplierName = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: true),
                    SupplierDocumentNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    TaxProfileId = table.Column<Guid>(type: "char(36)", nullable: true),
                    TaxRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    ExpenseAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ExpenseAccountCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    ExpenseAccountName = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    PaymentMethodId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PaymentMethodName = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    PaymentMethodType = table.Column<int>(type: "int", nullable: false),
                    PaymentAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PaymentAccountCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    PaymentAccountName = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    CashSessionId = table.Column<Guid>(type: "char(36)", nullable: true),
                    RegisterCode = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true),
                    CashNumber = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true),
                    CostCenterId = table.Column<Guid>(type: "char(36)", nullable: true),
                    CostCenterCode = table.Column<string>(type: "varchar(24)", maxLength: 24, nullable: true),
                    CostCenterName = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Expenses", x => x.Id);
                    table.UniqueConstraint("AK_Expenses_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_Expenses_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_CashSessions_TenantId_CashSessionId",
                        columns: x => new { x.TenantId, x.CashSessionId },
                        principalTable: "CashSessions",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_ChartAccounts_TenantId_ExpenseAccountId",
                        columns: x => new { x.TenantId, x.ExpenseAccountId },
                        principalTable: "ChartAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_ChartAccounts_TenantId_PaymentAccountId",
                        columns: x => new { x.TenantId, x.PaymentAccountId },
                        principalTable: "ChartAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_CostCenters_TenantId_CostCenterId",
                        columns: x => new { x.TenantId, x.CostCenterId },
                        principalTable: "CostCenters",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_Suppliers_TenantId_SupplierId",
                        columns: x => new { x.TenantId, x.SupplierId },
                        principalTable: "Suppliers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_TaxProfiles_TenantId_TaxProfileId",
                        columns: x => new { x.TenantId, x.TaxProfileId },
                        principalTable: "TaxProfiles",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_TenantPaymentMethods_TenantId_PaymentMethodId",
                        columns: x => new { x.TenantId, x.PaymentMethodId },
                        principalTable: "TenantPaymentMethods",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_CreatedByUserId",
                table: "Expenses",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_CashSessionId",
                table: "Expenses",
                columns: new[] { "TenantId", "CashSessionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_CostCenterId",
                table: "Expenses",
                columns: new[] { "TenantId", "CostCenterId" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_ExpenseAccountId",
                table: "Expenses",
                columns: new[] { "TenantId", "ExpenseAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_IdempotencyKey",
                table: "Expenses",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_IssuedOn_CreatedAtUtc",
                table: "Expenses",
                columns: new[] { "TenantId", "IssuedOn", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_Number",
                table: "Expenses",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_PaymentAccountId",
                table: "Expenses",
                columns: new[] { "TenantId", "PaymentAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_PaymentMethodId",
                table: "Expenses",
                columns: new[] { "TenantId", "PaymentMethodId" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_SupplierId_SupplierDocumentNumber",
                table: "Expenses",
                columns: new[] { "TenantId", "SupplierId", "SupplierDocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_TaxProfileId",
                table: "Expenses",
                columns: new[] { "TenantId", "TaxProfileId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Expenses");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CashSessions_TenantId_Id",
                table: "CashSessions");
        }
    }
}
