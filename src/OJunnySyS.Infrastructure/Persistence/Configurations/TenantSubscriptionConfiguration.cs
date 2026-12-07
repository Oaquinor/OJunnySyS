using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class TenantSubscriptionConfiguration : IEntityTypeConfiguration<TenantSubscription>
{
    public void Configure(EntityTypeBuilder<TenantSubscription> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Status });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.PlanCode).HasMaxLength(40).IsRequired();
        entity.Property(x => x.PlanName).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Interval).HasConversion<int>();
        entity.Property(x => x.Price).HasPrecision(11, 2).IsRequired();
        entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
    }
}

public sealed class TenantSubscriptionInvoiceConfiguration : IEntityTypeConfiguration<TenantSubscriptionInvoice>
{
    public void Configure(EntityTypeBuilder<TenantSubscriptionInvoice> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => x.Number).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.SubscriptionId, x.PeriodStartUtc, x.PeriodEndUtc }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantSubscription>().WithMany().HasForeignKey(x => new { x.TenantId, x.SubscriptionId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Number).HasMaxLength(32).IsRequired();
        entity.Property(x => x.PlanCode).HasMaxLength(40).IsRequired();
        entity.Property(x => x.PlanName).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Interval).HasConversion<int>();
        entity.Property(x => x.Amount).HasPrecision(11, 2).IsRequired();
        entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
    }
}

public sealed class TenantSubscriptionPaymentConfiguration : IEntityTypeConfiguration<TenantSubscriptionPayment>
{
    public void Configure(EntityTypeBuilder<TenantSubscriptionPayment> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Method, x.Reference }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.InvoiceId, x.Status });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantSubscriptionInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.InvoiceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Method).HasConversion<int>();
        entity.Property(x => x.Amount).HasPrecision(11, 2).IsRequired();
        entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(x => x.Reference).HasMaxLength(120).IsRequired();
        entity.HasIndex(x => x.CardNetSessionId).IsUnique();
        entity.Property(x => x.CardNetSessionId).HasMaxLength(80);
        entity.Property(x => x.CardNetSessionKeyProtected).HasMaxLength(2048);
        entity.Property(x => x.CardNetOrderId).HasMaxLength(20);
        entity.Property(x => x.CardNetTransactionId).HasMaxLength(6);
        entity.Property(x => x.CardNetAuthorizationCode).HasMaxLength(16);
        entity.Property(x => x.CardNetRetrievalReferenceNumber).HasMaxLength(24);
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.ReviewNote).HasMaxLength(240);
        entity.Property(x => x.ReceiptNumber).HasMaxLength(24);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
    }
}
