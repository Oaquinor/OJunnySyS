using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Reporting;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class ReportFavoriteConfiguration : IEntityTypeConfiguration<ReportFavorite>
{
    public void Configure(EntityTypeBuilder<ReportFavorite> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.UserId, x.ReportKey }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.ReportKey).HasMaxLength(40).IsRequired();

    }
}

public sealed class DashboardWidgetPreferenceConfiguration : IEntityTypeConfiguration<DashboardWidgetPreference>
{
    public void Configure(EntityTypeBuilder<DashboardWidgetPreference> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.UserId, x.WidgetKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.UserId, x.SortOrder }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.WidgetKey).HasMaxLength(40).IsRequired();

    }
}
