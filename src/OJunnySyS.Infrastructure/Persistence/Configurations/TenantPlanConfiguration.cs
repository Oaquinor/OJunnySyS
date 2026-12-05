using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class TenantPlanConfiguration : IEntityTypeConfiguration<TenantPlan>
{
    public void Configure(EntityTypeBuilder<TenantPlan> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => x.Code).IsUnique();
        entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
        entity.Property(x => x.MonthlyPrice).HasPrecision(11, 2).IsRequired();
        entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(x => x.IsAvailable).IsRequired();
        entity.Property(x => x.MaxUsers);
        entity.Property(x => x.MaxProducts);
    }
}
