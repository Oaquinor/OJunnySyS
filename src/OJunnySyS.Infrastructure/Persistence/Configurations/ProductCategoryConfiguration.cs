using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.HierarchyKey }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.ParentCategory).WithMany().HasForeignKey(x => new { x.TenantId, x.ParentCategoryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
        entity.Property(x => x.NormalizedName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.HierarchyKey).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
    }
}
