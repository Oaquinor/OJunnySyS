using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Cooperatives;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Tenancy;
namespace OJunnySyS.Infrastructure.Persistence.Configurations;
public sealed class CooperativeMemberConfiguration : IEntityTypeConfiguration<CooperativeMember>
{
    public void Configure(EntityTypeBuilder<CooperativeMember> b)
    {
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.CostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.CustomerId }).IsUnique();
        b.Property(x => x.Code).HasMaxLength(32); b.Property(x => x.Employer).HasMaxLength(120);
    }
}
public sealed class CooperativeAccountConfiguration : IEntityTypeConfiguration<CooperativeAccount>
{
    public void Configure(EntityTypeBuilder<CooperativeAccount> b)
    {
        b.HasKey(x => x.Id); b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasOne<CooperativeMember>().WithMany().HasForeignKey(x => new { x.TenantId, x.MemberId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        b.Property(x => x.Code).HasMaxLength(32); b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.Balance).HasPrecision(14, 2); b.Property(x => x.Revision).IsConcurrencyToken();
    }
}
public sealed class CooperativeMovementConfiguration : IEntityTypeConfiguration<CooperativeMovement>
{
    public void Configure(EntityTypeBuilder<CooperativeMovement> b)
    {
        b.HasKey(x => x.Id);
        b.HasOne<CooperativeAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.RequestId }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.AccountId, x.OccurredOn });
        b.Property(x => x.Amount).HasPrecision(14, 2); b.Property(x => x.Reference).HasMaxLength(160); b.Property(x => x.Revision).IsConcurrencyToken();
    }
}
public sealed class CooperativeLoanRequestConfiguration : IEntityTypeConfiguration<CooperativeLoanRequest>
{
    public void Configure(EntityTypeBuilder<CooperativeLoanRequest> b)
    {
        b.HasKey(x => x.Id);
        b.HasOne<CooperativeMember>().WithMany().HasForeignKey(x => new { x.TenantId, x.MemberId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.RequestId }).IsUnique();
        b.Property(x => x.Principal).HasPrecision(14, 2); b.Property(x => x.Currency).HasMaxLength(3); b.Property(x => x.Purpose).HasMaxLength(500); b.Property(x => x.Revision).IsConcurrencyToken();
        b.Property(x => x.ReviewReason).HasMaxLength(500); b.Property(x => x.ReviewEvidence).HasMaxLength(160);
    }
}
public sealed class CooperativeMemberBankAccountConfiguration : IEntityTypeConfiguration<CooperativeMemberBankAccount>
{
    public void Configure(EntityTypeBuilder<CooperativeMemberBankAccount> b)
    {
        b.HasKey(x => x.Id);
        b.HasOne<CooperativeMember>().WithMany().HasForeignKey(x => new { x.TenantId, x.MemberId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Bank).HasMaxLength(100); b.Property(x => x.ProtectedNumber).HasMaxLength(2000); b.Property(x => x.LastFour).HasMaxLength(4);
    }
}
