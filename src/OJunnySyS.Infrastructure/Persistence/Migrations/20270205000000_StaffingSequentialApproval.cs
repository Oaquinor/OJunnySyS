using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(StoreDbContext))]
[Migration("20270205000000_StaffingSequentialApproval")]
public partial class StaffingSequentialApproval : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "StaffingRequests", "Vacancies" })
        {
            migrationBuilder.AddColumn<string>("Objective", table, type: "longtext", nullable: true);
            migrationBuilder.AddColumn<string>("CompetenciesJson", table, type: "longtext", nullable: true);
            migrationBuilder.Sql($"UPDATE `{table}` SET `Objective` = '', `CompetenciesJson` = '[]'");
            migrationBuilder.AlterColumn<string>("Objective", table, type: "longtext", nullable: false, oldClrType: typeof(string), oldType: "longtext", oldNullable: true);
            migrationBuilder.AlterColumn<string>("CompetenciesJson", table, type: "longtext", nullable: false, oldClrType: typeof(string), oldType: "longtext", oldNullable: true);
        }
        // Existing requests retain their original approval contract; new requests opt in explicitly.
        migrationBuilder.AddColumn<bool>("RequiresManagerApproval", "StaffingRequests", type: "tinyint(1)", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<Guid>("ManagerApprovedBy", "StaffingRequests", type: "char(36)", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>("ManagerApprovedAtUtc", "StaffingRequests", type: "datetime", nullable: true);
        migrationBuilder.AddColumn<string>("ManagerDecision", "StaffingRequests", type: "longtext", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "StaffingRequests", "Vacancies" })
        {
            migrationBuilder.DropColumn("CompetenciesJson", table);
            migrationBuilder.DropColumn("Objective", table);
        }
        migrationBuilder.DropColumn("ManagerDecision", "StaffingRequests");
        migrationBuilder.DropColumn("ManagerApprovedAtUtc", "StaffingRequests");
        migrationBuilder.DropColumn("ManagerApprovedBy", "StaffingRequests");
        migrationBuilder.DropColumn("RequiresManagerApproval", "StaffingRequests");
    }
}
