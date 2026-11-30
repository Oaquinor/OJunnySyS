using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosRegisterDefaultPriceList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DefaultPriceListId",
                table: "PosRegisters",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisters_TenantId_DefaultPriceListId",
                table: "PosRegisters",
                columns: new[] { "TenantId", "DefaultPriceListId" });

            migrationBuilder.AddForeignKey(
                name: "FK_PosRegisters_PriceLists_TenantId_DefaultPriceListId",
                table: "PosRegisters",
                columns: new[] { "TenantId", "DefaultPriceListId" },
                principalTable: "PriceLists",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosRegisters_PriceLists_TenantId_DefaultPriceListId",
                table: "PosRegisters");

            migrationBuilder.DropIndex(
                name: "IX_PosRegisters_TenantId_DefaultPriceListId",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "DefaultPriceListId",
                table: "PosRegisters");
        }
    }
}
