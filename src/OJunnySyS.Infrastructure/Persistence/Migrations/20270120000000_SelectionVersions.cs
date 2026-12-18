using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SelectionVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "SelectionEvidence",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Step",
                table: "SelectionEvidence",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WorkflowVersion",
                table: "SelectionEvidence",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WorkflowVersion",
                table: "Candidacies",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "SelectionWorkflows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    VacancyId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Author = table.Column<Guid>(type: "char(36)", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "longtext", nullable: false),
                    StepsJson = table.Column<string>(type: "longtext", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SelectionWorkflows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SelectionWorkflows_Vacancies_TenantId_VacancyId",
                        columns: x => new { x.TenantId, x.VacancyId },
                        principalTable: "Vacancies",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SelectionWorkflows_TenantId_VacancyId_Version",
                table: "SelectionWorkflows",
                columns: new[] { "TenantId", "VacancyId", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SelectionWorkflows");

            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "SelectionEvidence");

            migrationBuilder.DropColumn(
                name: "Step",
                table: "SelectionEvidence");

            migrationBuilder.DropColumn(
                name: "WorkflowVersion",
                table: "SelectionEvidence");

            migrationBuilder.DropColumn(
                name: "WorkflowVersion",
                table: "Candidacies");
        }
    }
}
