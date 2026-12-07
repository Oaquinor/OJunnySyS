using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Crm;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.Stage, x.ExpectedCloseDate });
        entity.HasIndex(x => new { x.TenantId, x.AssignedToUserId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.SetNull);
        entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(2000);
        entity.Property(x => x.ExpectedValue).HasPrecision(14, 2);
        entity.Property(x => x.Stage).HasConversion<int>();

    }
}

public sealed class CrmActivityConfiguration : IEntityTypeConfiguration<CrmActivity>
{
    public void Configure(EntityTypeBuilder<CrmActivity> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.OccurredAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.Kind, x.DueAtUtc, x.CompletedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.AssignedToUserId, x.Kind, x.DueAtUtc, x.CompletedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Opportunity>().WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.SetNull);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.SetNull);
        entity.Property(x => x.Kind).HasConversion<int>();
        entity.Property(x => x.Subject).HasMaxLength(160).IsRequired();
        entity.Property(x => x.Details).HasMaxLength(2000);

    }
}
