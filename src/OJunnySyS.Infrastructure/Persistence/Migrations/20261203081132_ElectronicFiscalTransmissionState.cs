using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ElectronicFiscalTransmissionState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsConsumerSummary",
                table: "ElectronicFiscalDocuments",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SequenceUsed",
                table: "ElectronicFiscalDocuments",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmissionXml",
                table: "ElectronicFiscalDocuments",
                type: "longtext",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsConsumerSummary",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.DropColumn(
                name: "SequenceUsed",
                table: "ElectronicFiscalDocuments");

            migrationBuilder.DropColumn(
                name: "SubmissionXml",
                table: "ElectronicFiscalDocuments");
        }
    }
}
