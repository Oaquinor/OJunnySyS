using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PosRegisterDefaultSeller : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DefaultSellerUserId",
                table: "PosRegisters",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisters_DefaultSellerUserId",
                table: "PosRegisters",
                column: "DefaultSellerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PosRegisters_TenantId_DefaultSellerUserId",
                table: "PosRegisters",
                columns: new[] { "TenantId", "DefaultSellerUserId" });

            migrationBuilder.AddForeignKey(
                name: "FK_PosRegisters_AspNetUsers_DefaultSellerUserId",
                table: "PosRegisters",
                column: "DefaultSellerUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosRegisters_AspNetUsers_DefaultSellerUserId",
                table: "PosRegisters");

            migrationBuilder.DropIndex(
                name: "IX_PosRegisters_DefaultSellerUserId",
                table: "PosRegisters");

            migrationBuilder.DropIndex(
                name: "IX_PosRegisters_TenantId_DefaultSellerUserId",
                table: "PosRegisters");

            migrationBuilder.DropColumn(
                name: "DefaultSellerUserId",
                table: "PosRegisters");
        }
    }
}
