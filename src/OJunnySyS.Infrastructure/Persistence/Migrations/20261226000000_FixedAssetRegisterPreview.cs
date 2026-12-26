using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OJunnySyS.Infrastructure.Persistence;

#nullable disable

namespace OJunnySyS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(StoreDbContext))]
[Migration("20261226000000_FixedAssetRegisterPreview")]
public sealed class FixedAssetRegisterPreview : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FixedAssets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "char(36)", nullable: false),
                Code = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                Name = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                Category = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false),
                AcquiredOn = table.Column<DateTime>(type: "date", nullable: false),
                AcquisitionCost = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                ResidualValue = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                UsefulLifeMonths = table.Column<int>(type: "int", nullable: false),
                Location = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                SourceReference = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: true),
                IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                Revision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                TenantId = table.Column<Guid>(type: "char(36)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FixedAssets", x => x.Id);
                table.UniqueConstraint("AK_FixedAssets_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey(
                    name: "FK_FixedAssets_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySQL:Charset", "utf8mb4");

        migrationBuilder.CreateIndex(
            name: "IX_FixedAssets_TenantId_Code",
            table: "FixedAssets",
            columns: new[] { "TenantId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FixedAssets_TenantId_IsActive_AcquiredOn",
            table: "FixedAssets",
            columns: new[] { "TenantId", "IsActive", "AcquiredOn" });
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "FixedAssets");
}
