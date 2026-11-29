using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Reporting;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class ReportTemplateConfiguration : IEntityTypeConfiguration<ReportTemplate>
{
    public void Configure(EntityTypeBuilder<ReportTemplate> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        entity.Property(x => x.Code).HasMaxLength(60).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
        entity.Property(x => x.ReportType).HasMaxLength(40).IsRequired();
        entity.Property(x => x.DefinitionJson).HasColumnType("longtext").IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
