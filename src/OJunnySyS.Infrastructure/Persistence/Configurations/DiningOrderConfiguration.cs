using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Restaurant;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class DiningOrderConfiguration : IEntityTypeConfiguration<DiningOrder>
{
    public void Configure(EntityTypeBuilder<DiningOrder> builder)
    {
        builder.ToTable("DiningOrders");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.TenantId, x.OccupiedTable }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.SaleId }).IsUnique();
        builder.Property(x => x.Total).HasPrecision(14, 2);
        builder.Property(x => x.Cancellation).HasMaxLength(180);
        builder.Property(x => x.Revision).IsConcurrencyToken();
    }
}
