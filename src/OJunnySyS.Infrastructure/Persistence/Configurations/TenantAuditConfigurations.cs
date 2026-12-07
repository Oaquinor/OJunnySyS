using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => x.Slug).IsUnique();
        entity.HasIndex(x => x.OwnerEmail);
        entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
        entity.Property(x => x.Slug).HasMaxLength(80).IsRequired();
        entity.Property(x => x.OwnerEmail).HasMaxLength(254).IsRequired();
        entity.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
        entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(x => x.LegalName).HasMaxLength(160).HasDefaultValue(string.Empty).IsRequired();
        entity.Property(x => x.TaxIdentifier).HasMaxLength(40).HasDefaultValue(string.Empty).IsRequired();
        entity.Property(x => x.BusinessPhone).HasMaxLength(40).HasDefaultValue(string.Empty).IsRequired();
        entity.Property(x => x.BusinessAddress).HasMaxLength(240).HasDefaultValue(string.Empty).IsRequired();
        entity.Property(x => x.BusinessMunicipality).HasMaxLength(50).HasDefaultValue(string.Empty).IsRequired();
        entity.Property(x => x.BusinessProvince).HasMaxLength(50).HasDefaultValue(string.Empty).IsRequired();
        entity.Property(x => x.ReceiptHeader).HasMaxLength(240).HasDefaultValue(string.Empty).IsRequired();
        entity.Property(x => x.ReceiptFooter).HasMaxLength(240).HasDefaultValue("Gracias por su compra.").IsRequired();
        entity.Property(x => x.ReceiptPaperWidthMm).HasDefaultValue(80);
        entity.Property(x => x.ReceiptShowCustomer).HasDefaultValue(true);
        entity.Property(x => x.ReceiptShowSku).HasDefaultValue(true);
        entity.Property(x => x.ReceiptShowTax).HasDefaultValue(true);
        entity.Property(x => x.ReceiptDesign).HasMaxLength(20).HasDefaultValue("classic").IsRequired();
        entity.Property(x => x.ReceiptCompactLineSpacing).HasDefaultValue(false);
        entity.Property(x => x.ReceiptFontFamily).HasMaxLength(20).HasDefaultValue("modern").IsRequired();
        entity.Property(x => x.ReceiptFontSize).HasDefaultValue(12);
        entity.Property(x => x.ReceiptMarginLeftMm).HasDefaultValue(0);
        entity.Property(x => x.ReceiptMarginRightMm).HasDefaultValue(0);
        entity.Property(x => x.ReceiptShowUnitPrice).HasDefaultValue(true);
        entity.Property(x => x.ReceiptShowLineTotals).HasDefaultValue(true);
        entity.Property(x => x.DefaultTaxRate).HasPrecision(5, 4).HasDefaultValue(0.18m);
        entity.Property(x => x.PlanCode).HasMaxLength(40).IsRequired();

    }
}

public sealed class TenantPaymentMethodConfiguration : IEntityTypeConfiguration<TenantPaymentMethod>
{
    public void Configure(EntityTypeBuilder<TenantPaymentMethod> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Instructions).HasMaxLength(300);
        entity.Property(x => x.AccountLabel).HasMaxLength(120);
        entity.Property(x => x.AccountReference).HasMaxLength(100);
        entity.Property(x => x.QrPayload).HasMaxLength(2000);
        entity.Property(x => x.Type).HasConversion<int>();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class TenantAuditEventConfiguration : IEntityTypeConfiguration<TenantAuditEvent>
{
    public void Configure(EntityTypeBuilder<TenantAuditEvent> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.OccurredAtUtc, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.OccurredAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Action).HasConversion<int>();
        entity.Property(x => x.Module).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Screen).HasMaxLength(160);
        entity.Property(x => x.EntityType).HasMaxLength(120).IsRequired();
        entity.Property(x => x.Result).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Reason).HasMaxLength(500);
        entity.Property(x => x.EventCode).HasMaxLength(64);
        entity.Property(x => x.CorrelationId).HasMaxLength(64);
        entity.Property(x => x.ChangedFieldsJson).HasMaxLength(4000);
        entity.Property(x => x.ChangedValuesJson).HasMaxLength(8000);
        entity.Property(x => x.OccurredAtUtc).IsRequired();

    }
}

public sealed class PlatformAuditEventConfiguration : IEntityTypeConfiguration<PlatformAuditEvent>
{
    public void Configure(EntityTypeBuilder<PlatformAuditEvent> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.OccurredAtUtc, x.Id });
        entity.HasIndex(x => new { x.ActorUserId, x.OccurredAtUtc });
        entity.Property(x => x.ActorUserId).IsRequired();
        entity.Property(x => x.EventCode).HasMaxLength(64).IsRequired();
        entity.Property(x => x.ResourceType).HasMaxLength(120).IsRequired();
        entity.Property(x => x.CorrelationId).HasMaxLength(64);
        entity.Property(x => x.OccurredAtUtc).IsRequired();

    }
}

public sealed class AttachmentLegalHoldEventConfiguration : IEntityTypeConfiguration<AttachmentLegalHoldEvent>
{
    public void Configure(EntityTypeBuilder<AttachmentLegalHoldEvent> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.AttachmentKind, x.AttachmentId, x.OccurredAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.AttachmentKind).HasMaxLength(32).IsRequired();
        entity.Property(x => x.ParentNumber).HasMaxLength(100).IsRequired();
        entity.Property(x => x.FileName).HasMaxLength(180).IsRequired();
        entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        entity.Property(x => x.OccurredAtUtc).IsRequired();
        entity.Property(x => x.AttachmentRevision).IsRequired();

    }
}
