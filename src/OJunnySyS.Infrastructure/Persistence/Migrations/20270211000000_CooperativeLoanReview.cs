using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CooperativeLoanReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReviewEvidence",
                table: "CooperativeLoanRequests",
                type: "varchar(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewReason",
                table: "CooperativeLoanRequests",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAtUtc",
                table: "CooperativeLoanRequests",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedBy",
                table: "CooperativeLoanRequests",
                type: "char(36)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReviewEvidence",
                table: "CooperativeLoanRequests");

            migrationBuilder.DropColumn(
                name: "ReviewReason",
                table: "CooperativeLoanRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedAtUtc",
                table: "CooperativeLoanRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                table: "CooperativeLoanRequests");
        }
    }
}
