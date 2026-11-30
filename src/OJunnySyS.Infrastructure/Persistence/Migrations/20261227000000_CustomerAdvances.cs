using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomerAdvances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerAdvances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    CustomerId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CustomerName = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: false),
                    Number = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    ReceivedByUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "char(36)", nullable: false),
                    PaymentMethodId = table.Column<Guid>(type: "char(36)", nullable: false),
                    MethodName = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    MethodType = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Reference = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true),
                    LedgerAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CashSessionId = table.Column<Guid>(type: "char(36)", nullable: true),
                    RegisterCode = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    IssuedOn = table.Column<DateTime>(type: "date", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAdvances", x => x.Id);
                    table.UniqueConstraint("AK_CustomerAdvances_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_CustomerAdvances_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerAdvances_ChartAccounts_TenantId_LedgerAccountId",
                        columns: x => new { x.TenantId, x.LedgerAccountId },
                        principalTable: "ChartAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerAdvances_Customers_TenantId_CustomerId",
                        columns: x => new { x.TenantId, x.CustomerId },
                        principalTable: "Customers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerAdvances_TenantPaymentMethods_TenantId_PaymentMethod~",
                        columns: x => new { x.TenantId, x.PaymentMethodId },
                        principalTable: "TenantPaymentMethods",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerAdvances_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "CustomerAdvanceApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    CustomerAdvanceId = table.Column<Guid>(type: "char(36)", nullable: false),
                    SaleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CustomerId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    AppliedOn = table.Column<DateTime>(type: "date", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "char(36)", nullable: false),
                    RequestFingerprint = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAdvanceApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerAdvanceApplications_CustomerAdvances_TenantId_Custom~",
                        columns: x => new { x.TenantId, x.CustomerAdvanceId },
                        principalTable: "CustomerAdvances",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerAdvanceApplications_Customers_TenantId_CustomerId",
                        columns: x => new { x.TenantId, x.CustomerId },
                        principalTable: "Customers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerAdvanceApplications_Sales_TenantId_SaleId",
                        columns: x => new { x.TenantId, x.SaleId },
                        principalTable: "Sales",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerAdvanceApplications_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvanceApplications_TenantId_CustomerAdvanceId",
                table: "CustomerAdvanceApplications",
                columns: new[] { "TenantId", "CustomerAdvanceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvanceApplications_TenantId_CustomerId",
                table: "CustomerAdvanceApplications",
                columns: new[] { "TenantId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvanceApplications_TenantId_IdempotencyKey",
                table: "CustomerAdvanceApplications",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvanceApplications_TenantId_SaleId",
                table: "CustomerAdvanceApplications",
                columns: new[] { "TenantId", "SaleId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvances_CashSessionId",
                table: "CustomerAdvances",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvances_TenantId_CustomerId_IssuedOn",
                table: "CustomerAdvances",
                columns: new[] { "TenantId", "CustomerId", "IssuedOn" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvances_TenantId_IdempotencyKey",
                table: "CustomerAdvances",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvances_TenantId_LedgerAccountId",
                table: "CustomerAdvances",
                columns: new[] { "TenantId", "LedgerAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvances_TenantId_Number",
                table: "CustomerAdvances",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAdvances_TenantId_PaymentMethodId",
                table: "CustomerAdvances",
                columns: new[] { "TenantId", "PaymentMethodId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerAdvanceApplications");

            migrationBuilder.DropTable(
                name: "CustomerAdvances");
        }
    }
}
