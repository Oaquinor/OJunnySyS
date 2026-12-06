using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class ElectronicFiscalCertificationApprovalAttemptType : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "DocumentType",
            table: "ElectronicFiscalCertificationAttempts",
            type: "varchar(5)",
            maxLength: 5,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(2)",
            oldMaxLength: 2);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "DocumentType",
            table: "ElectronicFiscalCertificationAttempts",
            type: "varchar(2)",
            maxLength: 2,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(5)",
            oldMaxLength: 5);
    }
}
