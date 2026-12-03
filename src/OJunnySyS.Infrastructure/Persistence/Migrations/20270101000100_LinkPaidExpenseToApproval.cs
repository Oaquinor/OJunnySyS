using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkPaidExpenseToApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApprovalRequestId",
                table: "Expenses",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId_ApprovalRequestId",
                table: "Expenses",
                columns: new[] { "TenantId", "ApprovalRequestId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_ExpenseApprovalRequests_TenantId_ApprovalRequestId",
                table: "Expenses",
                columns: new[] { "TenantId", "ApprovalRequestId" },
                principalTable: "ExpenseApprovalRequests",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_ExpenseApprovalRequests_TenantId_ApprovalRequestId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_TenantId_ApprovalRequestId",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ApprovalRequestId",
                table: "Expenses");
        }
    }
}
