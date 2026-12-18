using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecruitmentWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SelectionEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    CandidacyId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Reviewer = table.Column<Guid>(type: "char(36)", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "longtext", nullable: false),
                    Fulfilled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ProtectedFile = table.Column<byte[]>(type: "longblob", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SelectionEvidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SelectionEvidence_Candidacies_TenantId_CandidacyId",
                        columns: x => new { x.TenantId, x.CandidacyId },
                        principalTable: "Candidacies",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "StaffingRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    GroupId = table.Column<Guid>(type: "char(36)", nullable: false),
                    RequestedBy = table.Column<Guid>(type: "char(36)", nullable: false),
                    OwnerId = table.Column<Guid>(type: "char(36)", nullable: false),
                    OwnerName = table.Column<string>(type: "longtext", nullable: false),
                    RequiredBy = table.Column<DateTime>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "longtext", nullable: false),
                    Title = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                    Slots = table.Column<int>(type: "int", nullable: false),
                    RulesJson = table.Column<string>(type: "longtext", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Decision = table.Column<string>(type: "longtext", nullable: true),
                    DecidedBy = table.Column<Guid>(type: "char(36)", nullable: true),
                    VacancyId = table.Column<Guid>(type: "char(36)", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffingRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffingRequests_Vacancies_TenantId_VacancyId",
                        columns: x => new { x.TenantId, x.VacancyId },
                        principalTable: "Vacancies",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SelectionEvidence_TenantId_CandidacyId",
                table: "SelectionEvidence",
                columns: new[] { "TenantId", "CandidacyId" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingRequests_TenantId_GroupId_Title",
                table: "StaffingRequests",
                columns: new[] { "TenantId", "GroupId", "Title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffingRequests_TenantId_VacancyId",
                table: "StaffingRequests",
                columns: new[] { "TenantId", "VacancyId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SelectionEvidence");

            migrationBuilder.DropTable(
                name: "StaffingRequests");
        }
    }
}
