using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExpenseApprovalRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExpenseApprovalRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Number = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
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
                    CostCenterId = table.Column<Guid>(type: "char(36)", nullable: true),
                    CostCenterCode = table.Column<string>(type: "varchar(24)", maxLength: 24, nullable: true),
                    CostCenterName = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    Justification = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    DecidedByUserId = table.Column<Guid>(type: "char(36)", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    DecisionNote = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    ExpenseId = table.Column<Guid>(type: "char(36)", nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseApprovalRequests", x => x.Id);
                    table.UniqueConstraint("AK_ExpenseApprovalRequests_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_AspNetUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_ChartAccounts_TenantId_ExpenseAccoun~",
                        columns: x => new { x.TenantId, x.ExpenseAccountId },
                        principalTable: "ChartAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_CostCenters_TenantId_CostCenterId",
                        columns: x => new { x.TenantId, x.CostCenterId },
                        principalTable: "CostCenters",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_Expenses_TenantId_ExpenseId",
                        columns: x => new { x.TenantId, x.ExpenseId },
                        principalTable: "Expenses",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_Suppliers_TenantId_SupplierId",
                        columns: x => new { x.TenantId, x.SupplierId },
                        principalTable: "Suppliers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_TaxProfiles_TenantId_TaxProfileId",
                        columns: x => new { x.TenantId, x.TaxProfileId },
                        principalTable: "TaxProfiles",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseApprovalRequests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_DecidedByUserId",
                table: "ExpenseApprovalRequests",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_RequestedByUserId",
                table: "ExpenseApprovalRequests",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_TenantId_CostCenterId",
                table: "ExpenseApprovalRequests",
                columns: new[] { "TenantId", "CostCenterId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_TenantId_ExpenseAccountId",
                table: "ExpenseApprovalRequests",
                columns: new[] { "TenantId", "ExpenseAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_TenantId_ExpenseId",
                table: "ExpenseApprovalRequests",
                columns: new[] { "TenantId", "ExpenseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_TenantId_Number",
                table: "ExpenseApprovalRequests",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_TenantId_Status_CreatedAtUtc",
                table: "ExpenseApprovalRequests",
                columns: new[] { "TenantId", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_TenantId_SupplierId",
                table: "ExpenseApprovalRequests",
                columns: new[] { "TenantId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseApprovalRequests_TenantId_TaxProfileId",
                table: "ExpenseApprovalRequests",
                columns: new[] { "TenantId", "TaxProfileId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExpenseApprovalRequests");
        }
    }
}
