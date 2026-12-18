using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> entity)
    {
        entity.Property(x => x.StockOnHand).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.Property(x => x.Barcode).HasMaxLength(64);
        entity.Property(x => x.ImageUrl).HasMaxLength(500);
        entity.Property(x => x.VariantFamily).HasMaxLength(120);
        entity.Property(x => x.VariantLabel).HasMaxLength(160);
        entity.HasIndex(x => new { x.TenantId, x.Sku }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Barcode }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.IsActive, x.Name });
        entity.HasIndex(x => new { x.TenantId, x.VariantFamily, x.VariantLabel }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.TaxProfile).WithMany().HasForeignKey(x => new { x.TenantId, x.TaxProfileId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.ProductCategory).WithMany().HasForeignKey(x => new { x.TenantId, x.ProductCategoryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
        entity.Property(x => x.Category).HasMaxLength(80);
        entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
        entity.Property(x => x.UnitCost).HasPrecision(14, 4).HasDefaultValue(0m);
        entity.Property(x => x.UncostedQuantity).HasPrecision(18, 4).HasDefaultValue(0m);
        entity.Property(x => x.TaxRateOverride).HasPrecision(5, 4);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        entity.Property(x => x.Revision).HasDefaultValue(0L);
    }
}
