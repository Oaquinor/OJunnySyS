using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Infrastructure.Identity;
namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.IssuedOn, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.ApprovalRequestId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.SupplierId, x.SupplierDocumentNumber }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TaxProfile>().WithMany().HasForeignKey(x => new { x.TenantId, x.TaxProfileId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.ExpenseAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CashSession>().WithMany().HasForeignKey(x => new { x.TenantId, x.CashSessionId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.CostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ExpenseApprovalRequest>().WithMany().HasForeignKey(x => new { x.TenantId, x.ApprovalRequestId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
        entity.Property(x => x.SupplierName).HasMaxLength(160);
        entity.Property(x => x.SupplierDocumentNumber).HasMaxLength(100);
        entity.Property(x => x.IssuedOn).HasColumnType("date");
        entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        entity.Property(x => x.Subtotal).HasPrecision(14, 2);
        entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        entity.Property(x => x.Total).HasPrecision(14, 2);
        entity.Property(x => x.ExpenseAccountCode).HasMaxLength(20).IsRequired();
        entity.Property(x => x.ExpenseAccountName).HasMaxLength(120).IsRequired();
        entity.Property(x => x.PaymentMethodName).HasMaxLength(80).IsRequired();
        entity.Property(x => x.PaymentMethodType).HasConversion<int>();
        entity.Property(x => x.PaymentAccountCode).HasMaxLength(20).IsRequired();
        entity.Property(x => x.PaymentAccountName).HasMaxLength(120).IsRequired();
        entity.Property(x => x.RegisterCode).HasMaxLength(40);
        entity.Property(x => x.CashNumber).HasMaxLength(64);
        entity.Property(x => x.CostCenterCode).HasMaxLength(24);
        entity.Property(x => x.CostCenterName).HasMaxLength(120);

    }
}

public sealed class ExpenseApprovalRequestConfiguration : IEntityTypeConfiguration<ExpenseApprovalRequest>
{
    public void Configure(EntityTypeBuilder<ExpenseApprovalRequest> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TaxProfile>().WithMany().HasForeignKey(x => new { x.TenantId, x.TaxProfileId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.ExpenseAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.CostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Expense>().WithMany().HasForeignKey(x => new { x.TenantId, x.ExpenseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
        entity.Property(x => x.SupplierName).HasMaxLength(160);
        entity.Property(x => x.SupplierDocumentNumber).HasMaxLength(100);
        entity.Property(x => x.IssuedOn).HasColumnType("date");
        entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        entity.Property(x => x.Subtotal).HasPrecision(14, 2);
        entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        entity.Property(x => x.Total).HasPrecision(14, 2);
        entity.Property(x => x.ExpenseAccountCode).HasMaxLength(20).IsRequired();
        entity.Property(x => x.ExpenseAccountName).HasMaxLength(120).IsRequired();
        entity.Property(x => x.CostCenterCode).HasMaxLength(24);
        entity.Property(x => x.CostCenterName).HasMaxLength(120);
        entity.Property(x => x.Justification).HasMaxLength(1000);
        entity.Property(x => x.DecisionNote).HasMaxLength(500);
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.Revision).IsConcurrencyToken();
        entity.HasMany<ExpenseApprovalAttachment>(nameof(ExpenseApprovalRequest.Attachments)).WithOne()
            .HasForeignKey(x => new { x.TenantId, x.ExpenseApprovalRequestId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(nameof(ExpenseApprovalRequest.Attachments)).UsePropertyAccessMode(PropertyAccessMode.Field);

    }
}

public sealed class ExpenseApprovalAttachmentConfiguration : IEntityTypeConfiguration<ExpenseApprovalAttachment>
{
    public void Configure(EntityTypeBuilder<ExpenseApprovalAttachment> entity)
    {
        entity.HasKey(x => x.Id); entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.ExpenseApprovalRequestId });
        entity.Property(x => x.FileName).HasMaxLength(180).IsRequired();
        entity.Property(x => x.ContentType).HasMaxLength(80).IsRequired();
        entity.Property(x => x.SizeBytes).IsRequired(); entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        entity.Property(x => x.LegalHoldReason).HasMaxLength(500);
        entity.Property(x => x.LegalHoldReleaseReason).HasMaxLength(500);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(1L);
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);

    }
}

public sealed class ExpenseApprovalAttachmentContentConfiguration : IEntityTypeConfiguration<ExpenseApprovalAttachmentContent>
{
    public void Configure(EntityTypeBuilder<ExpenseApprovalAttachmentContent> entity)
    {
        entity.HasKey(x => x.Id); entity.HasIndex(x => new { x.TenantId, x.AttachmentId }).IsUnique();
        entity.Property(x => x.Content).HasColumnType("longblob").IsRequired();
        entity.HasOne<ExpenseApprovalAttachment>().WithOne().HasForeignKey<ExpenseApprovalAttachmentContent>(x => new { x.TenantId, x.AttachmentId })
            .HasPrincipalKey<ExpenseApprovalAttachment>(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);

    }
}

public sealed class RecurringExpenseScheduleConfiguration : IEntityTypeConfiguration<RecurringExpenseSchedule>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseSchedule> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.IsActive, x.NextDueOn });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TaxProfile>().WithMany().HasForeignKey(x => new { x.TenantId, x.TaxProfileId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.ExpenseAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.CostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Name).HasMaxLength(120).IsRequired(); entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
        entity.Property(x => x.Subtotal).HasPrecision(14, 2); entity.Property(x => x.Recurrence).HasConversion<int>();
        entity.Property(x => x.StartsOn).HasColumnType("date"); entity.Property(x => x.EndsOn).HasColumnType("date"); entity.Property(x => x.NextDueOn).HasColumnType("date");

    }
}

public sealed class RecurringExpenseOccurrenceConfiguration : IEntityTypeConfiguration<RecurringExpenseOccurrence>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseOccurrence> entity)
    {
        entity.HasKey(x => x.Id); entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.ScheduleId, x.DueOn }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.ResolvedAtUtc, x.DueOn });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Schedule).WithMany().HasForeignKey(x => new { x.TenantId, x.ScheduleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Expense>().WithMany().HasForeignKey(x => new { x.TenantId, x.ExpenseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.DueOn).HasColumnType("date"); entity.Property(x => x.Resolution).HasMaxLength(16);

    }
}
