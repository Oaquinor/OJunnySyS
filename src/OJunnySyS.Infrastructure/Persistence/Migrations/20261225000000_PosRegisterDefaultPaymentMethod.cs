using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosRegisterDefaultPaymentMethod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DefaultPaymentMethodId",
                table: "PosRegisters",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisters_TenantId_DefaultPaymentMethodId",
                table: "PosRegisters",
                columns: new[] { "TenantId", "DefaultPaymentMethodId" });

            migrationBuilder.AddForeignKey(
                name: "FK_PosRegisters_TenantPaymentMethods_TenantId_DefaultPaymentMet~",
                table: "PosRegisters",
                columns: new[] { "TenantId", "DefaultPaymentMethodId" },
                principalTable: "TenantPaymentMethods",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosRegisters_TenantPaymentMethods_TenantId_DefaultPaymentMet~",
                table: "PosRegisters");

            migrationBuilder.DropIndex(
                name: "IX_PosRegisters_TenantId_DefaultPaymentMethodId",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "DefaultPaymentMethodId",
                table: "PosRegisters");
        }
    }
}
