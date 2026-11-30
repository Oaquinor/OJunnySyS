using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();
        entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
        entity.Property(x => x.NormalizedName).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(240);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
