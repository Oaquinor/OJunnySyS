using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Banking;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class AccountingPeriodControlConfiguration : IEntityTypeConfiguration<AccountingPeriodControl>
{
    public void Configure(EntityTypeBuilder<AccountingPeriodControl> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.PeriodStart }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.CloseReason).HasMaxLength(500).IsRequired();
        entity.Property(x => x.ReopenReason).HasMaxLength(500);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class ChartAccountConfiguration : IEntityTypeConfiguration<ChartAccount>
{
    public void Configure(EntityTypeBuilder<ChartAccount> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Code).HasMaxLength(20).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(240);
        entity.Property(x => x.Type).HasConversion<int>();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class BudgetAllocationConfiguration : IEntityTypeConfiguration<BudgetAllocation>
{
    public void Configure(EntityTypeBuilder<BudgetAllocation> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.PeriodStart, x.AccountId, x.ScopeKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.PeriodStart, x.CostCenterId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.CostCenterId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        entity.Property(x => x.AccountName).HasMaxLength(120).IsRequired();
        entity.Property(x => x.CostCenterCode).HasMaxLength(24);
        entity.Property(x => x.CostCenterName).HasMaxLength(120);
        entity.Property(x => x.ScopeKey).HasMaxLength(32).IsRequired();
        entity.Property(x => x.PlannedAmount).HasPrecision(14, 2);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class CostCenterConfiguration : IEntityTypeConfiguration<CostCenter>
{
    public void Configure(EntityTypeBuilder<CostCenter> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Code).HasMaxLength(24).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(240);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.LedgerAccountId }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Institution).HasMaxLength(100).IsRequired();
        entity.Property(x => x.AccountSuffix).HasMaxLength(4);
        entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.EntryDate, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceId }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
        entity.Property(x => x.SourceType).HasMaxLength(40);
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.TotalDebit).HasPrecision(14, 2);
        entity.Property(x => x.TotalCredit).HasPrecision(14, 2);
        entity.HasMany<JournalEntryLine>(nameof(JournalEntry.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.JournalEntryId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(nameof(JournalEntry.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);

    }
}

public sealed class JournalEntryLineConfiguration : IEntityTypeConfiguration<JournalEntryLine>
{
    public void Configure(EntityTypeBuilder<JournalEntryLine> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.CostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        entity.Property(x => x.AccountName).HasMaxLength(120).IsRequired();
        entity.Property(x => x.Debit).HasPrecision(14, 2);
        entity.Property(x => x.Credit).HasPrecision(14, 2);
        entity.Property(x => x.Memo).HasMaxLength(160);
        entity.Property(x => x.CostCenterCode).HasMaxLength(24);
        entity.Property(x => x.CostCenterName).HasMaxLength(120);

    }
}

public sealed class BankReconciliationConfiguration : IEntityTypeConfiguration<BankReconciliation>
{
    public void Configure(EntityTypeBuilder<BankReconciliation> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.BankAccountId, x.StatementNumber }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.BankAccountId, x.PeriodEnd });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<BankAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.BankAccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany<BankStatementLine>(nameof(BankReconciliation.Lines)).WithOne()
            .HasForeignKey(x => new { x.TenantId, x.BankReconciliationId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        entity.Navigation(nameof(BankReconciliation.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        entity.Property(x => x.StatementNumber).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.OpeningBalance).HasPrecision(14, 2);
        entity.Property(x => x.ClosingBalance).HasPrecision(14, 2);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class BankStatementLineConfiguration : IEntityTypeConfiguration<BankStatementLine>
{
    public void Configure(EntityTypeBuilder<BankStatementLine> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.BankReconciliationId, x.TransactionDate });
        entity.HasIndex(x => new { x.TenantId, x.JournalEntryLineId }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<BankReconciliation>().WithMany(nameof(BankReconciliation.Lines))
            .HasForeignKey(x => new { x.TenantId, x.BankReconciliationId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<JournalEntryLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.JournalEntryLineId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Description).HasMaxLength(180).IsRequired();
        entity.Property(x => x.Amount).HasPrecision(14, 2);
        entity.Property(x => x.Reference).HasMaxLength(120);

    }
}

public sealed class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.SessionId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.CashPaymentMethodId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.CounterAccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Amount).HasPrecision(14, 2);
        entity.Property(x => x.Description).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Number).HasMaxLength(64).IsRequired();

    }
}
