using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;
namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class FixedAssetApprovalConfiguration : IEntityTypeConfiguration<FixedAssetApproval>
{
    public void Configure(EntityTypeBuilder<FixedAssetApproval> b)
    {
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.TenantId, x.AssetId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.AcquisitionJournalId }).IsUnique();
        b.HasOne<FixedAsset>().WithMany().HasForeignKey(x => new { x.TenantId, x.AssetId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasConstraintName("FK_FixedAssetApprovals_Asset").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<JournalEntry>().WithMany().HasForeignKey(x => new { x.TenantId, x.AcquisitionJournalId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasConstraintName("FK_FixedAssetApprovals_Journal").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.AcquisitionAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasConstraintName("FK_FixedAssetApprovals_Acquisition").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.AccumulatedAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasConstraintName("FK_FixedAssetApprovals_Accumulated").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.ExpenseAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasConstraintName("FK_FixedAssetApprovals_Expense").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Cost).HasPrecision(14, 2);
        b.Property(x => x.Residual).HasPrecision(14, 2);
        b.Property(x => x.Method).HasMaxLength(40).IsRequired();
    }
}
