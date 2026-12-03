using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniqueScenarioXmlPerTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFiscalCertificationAttempts_TenantId_XmlSha256",
                table: "ElectronicFiscalCertificationAttempts",
                columns: new[] { "TenantId", "XmlSha256" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ElectronicFiscalCertificationAttempts_TenantId_XmlSha256",
                table: "ElectronicFiscalCertificationAttempts");
        }
    }
}
