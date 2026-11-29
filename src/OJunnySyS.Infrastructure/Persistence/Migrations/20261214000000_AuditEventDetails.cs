using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditEventDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChangedValuesJson",
                table: "TenantAuditEvents",
                type: "varchar(8000)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EventCode",
                table: "TenantAuditEvents",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Module",
                table: "TenantAuditEvents",
                type: "varchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "General");

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "TenantAuditEvents",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Result",
                table: "TenantAuditEvents",
                type: "varchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Committed");

            migrationBuilder.AddColumn<string>(
                name: "Screen",
                table: "TenantAuditEvents",
                type: "varchar(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectUserId",
                table: "TenantAuditEvents",
                type: "char(36)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChangedValuesJson",
                table: "TenantAuditEvents");

            migrationBuilder.DropColumn(
                name: "EventCode",
                table: "TenantAuditEvents");

            migrationBuilder.DropColumn(
                name: "Module",
                table: "TenantAuditEvents");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "TenantAuditEvents");

            migrationBuilder.DropColumn(
                name: "Result",
                table: "TenantAuditEvents");

            migrationBuilder.DropColumn(
                name: "Screen",
                table: "TenantAuditEvents");

            migrationBuilder.DropColumn(
                name: "SubjectUserId",
                table: "TenantAuditEvents");
        }
    }
}
