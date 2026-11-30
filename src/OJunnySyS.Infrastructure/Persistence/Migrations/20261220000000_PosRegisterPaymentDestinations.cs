using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosRegisterPaymentDestinations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BankAccountId",
                table: "SalePayments",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankAccountName",
                table: "SalePayments",
                type: "varchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PosRegisterPaymentDestinations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    RegisterId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PaymentMethodId = table.Column<Guid>(type: "char(36)", nullable: false),
                    BankAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosRegisterPaymentDestinations", x => x.Id);
                    table.UniqueConstraint("AK_PosRegisterPaymentDestinations_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_PosRegisterPaymentDestinations_BankAccounts_TenantId_BankAcc~",
                        columns: x => new { x.TenantId, x.BankAccountId },
                        principalTable: "BankAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PosRegisterPaymentDestinations_PosRegisters_TenantId_Registe~",
                        columns: x => new { x.TenantId, x.RegisterId },
                        principalTable: "PosRegisters",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PosRegisterPaymentDestinations_TenantPaymentMethods_TenantId~",
                        columns: x => new { x.TenantId, x.PaymentMethodId },
                        principalTable: "TenantPaymentMethods",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PosRegisterPaymentDestinations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SalePayments_TenantId_BankAccountId",
                table: "SalePayments",
                columns: new[] { "TenantId", "BankAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisterPaymentDestinations_TenantId_BankAccountId",
                table: "PosRegisterPaymentDestinations",
                columns: new[] { "TenantId", "BankAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisterPaymentDestinations_TenantId_PaymentMethodId",
                table: "PosRegisterPaymentDestinations",
                columns: new[] { "TenantId", "PaymentMethodId" });

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisterPaymentDestinations_TenantId_RegisterId_PaymentMe~",
                table: "PosRegisterPaymentDestinations",
                columns: new[] { "TenantId", "RegisterId", "PaymentMethodId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SalePayments_BankAccounts_TenantId_BankAccountId",
                table: "SalePayments",
                columns: new[] { "TenantId", "BankAccountId" },
                principalTable: "BankAccounts",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalePayments_BankAccounts_TenantId_BankAccountId",
                table: "SalePayments");

            migrationBuilder.DropTable(
                name: "PosRegisterPaymentDestinations");

            migrationBuilder.DropIndex(
                name: "IX_SalePayments_TenantId_BankAccountId",
                table: "SalePayments");

            migrationBuilder.DropColumn(
                name: "BankAccountId",
                table: "SalePayments");

            migrationBuilder.DropColumn(
                name: "BankAccountName",
                table: "SalePayments");
        }
    }
}
