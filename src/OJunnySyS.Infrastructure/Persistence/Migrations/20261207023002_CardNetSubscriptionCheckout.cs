using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CardNetSubscriptionCheckout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CardNetAuthorizationCode",
                table: "TenantSubscriptionPayments",
                type: "varchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardNetOrderId",
                table: "TenantSubscriptionPayments",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardNetRetrievalReferenceNumber",
                table: "TenantSubscriptionPayments",
                type: "varchar(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardNetSessionId",
                table: "TenantSubscriptionPayments",
                type: "varchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardNetSessionKeyProtected",
                table: "TenantSubscriptionPayments",
                type: "varchar(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardNetTransactionId",
                table: "TenantSubscriptionPayments",
                type: "varchar(6)",
                maxLength: 6,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionPayments_CardNetSessionId",
                table: "TenantSubscriptionPayments",
                column: "CardNetSessionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptionPayments_CardNetSessionId",
                table: "TenantSubscriptionPayments");

            migrationBuilder.DropColumn(
                name: "CardNetAuthorizationCode",
                table: "TenantSubscriptionPayments");

            migrationBuilder.DropColumn(
                name: "CardNetOrderId",
                table: "TenantSubscriptionPayments");

            migrationBuilder.DropColumn(
                name: "CardNetRetrievalReferenceNumber",
                table: "TenantSubscriptionPayments");

            migrationBuilder.DropColumn(
                name: "CardNetSessionId",
                table: "TenantSubscriptionPayments");

            migrationBuilder.DropColumn(
                name: "CardNetSessionKeyProtected",
                table: "TenantSubscriptionPayments");

            migrationBuilder.DropColumn(
                name: "CardNetTransactionId",
                table: "TenantSubscriptionPayments");
        }
    }
}
