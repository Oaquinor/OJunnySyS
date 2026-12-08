using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class SalesInvoiceDraftConfiguration : IEntityTypeConfiguration<SalesInvoiceDraft>
{
    public void Configure(EntityTypeBuilder<SalesInvoiceDraft> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
        entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
        entity.Property(x => x.DocumentJson).HasColumnType("longtext").IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.IssuedSaleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
