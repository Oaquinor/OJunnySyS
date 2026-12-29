using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace OJunnySyS.Infrastructure.Persistence.Migrations;
[DbContext(typeof(StoreDbContext))]
[Migration("20270209000000_FixedAssetApproval")]
public sealed class FixedAssetApproval : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable("FixedAssetApprovals", table => new
        {
                Id = table.Column<Guid>(type: "char(36)", nullable: false),
                TenantId = table.Column<Guid>(type: "char(36)", nullable: false),
                AssetId = table.Column<Guid>(type: "char(36)", nullable: false),
                AssetRevision = table.Column<long>(type: "bigint", nullable: false),
                AcquisitionJournalId = table.Column<Guid>(type: "char(36)", nullable: false),
                AcquisitionAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                AccumulatedAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                ExpenseAccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                StartDate = table.Column<DateTime>(type: "date", nullable: false),
                Cost = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                Residual = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                LifeMonths = table.Column<int>(type: "int", nullable: false),
                ApprovedBy = table.Column<Guid>(type: "char(36)", nullable: false),
                ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                Method = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                ConfirmedContraAsset = table.Column<bool>(type: "tinyint(1)", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_FixedAssetApprovals", x => x.Id);
            table.ForeignKey("FK_FixedAssetApprovals_AspNetUsers_ApprovedBy", x => x.ApprovedBy, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_FixedAssetApprovals_Asset", x => new { x.TenantId, x.AssetId }, "FixedAssets", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_FixedAssetApprovals_Journal", x => new { x.TenantId, x.AcquisitionJournalId }, "JournalEntries", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_FixedAssetApprovals_Acquisition", x => new { x.TenantId, x.AcquisitionAccountId }, "ChartAccounts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_FixedAssetApprovals_Accumulated", x => new { x.TenantId, x.AccumulatedAccountId }, "ChartAccounts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_FixedAssetApprovals_Expense", x => new { x.TenantId, x.ExpenseAccountId }, "ChartAccounts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        }).Annotation("MySQL:Charset", "utf8mb4");
        migrationBuilder.CreateIndex("IX_FixedAssetApprovals_ApprovedBy", "FixedAssetApprovals", "ApprovedBy");
        migrationBuilder.CreateIndex("IX_FixedAssetApprovals_TenantId_AssetId", "FixedAssetApprovals", new[] { "TenantId", "AssetId" }, unique: true);
        migrationBuilder.CreateIndex("IX_FixedAssetApprovals_TenantId_AcquisitionJournalId", "FixedAssetApprovals", new[] { "TenantId", "AcquisitionJournalId" }, unique: true);
        migrationBuilder.CreateIndex("IX_FixedAssetApprovals_TenantId_AcquisitionAccountId", "FixedAssetApprovals", new[] { "TenantId", "AcquisitionAccountId" });
        migrationBuilder.CreateIndex("IX_FixedAssetApprovals_TenantId_AccumulatedAccountId", "FixedAssetApprovals", new[] { "TenantId", "AccumulatedAccountId" });
        migrationBuilder.CreateIndex("IX_FixedAssetApprovals_TenantId_ExpenseAccountId", "FixedAssetApprovals", new[] { "TenantId", "ExpenseAccountId" });
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("FixedAssetApprovals");
}
