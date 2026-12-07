using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Crm;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Banking;
using OJunnySyS.Domain.Reporting;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Features.CustomFields;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class StoreDbContext(DbContextOptions<StoreDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PriceList> PriceLists => Set<PriceList>();
    public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<ReportTemplate> ReportTemplates => Set<ReportTemplate>();
    public DbSet<TaxProfile> TaxProfiles => Set<TaxProfile>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomFieldDefinition> CustomFieldDefinitions => Set<CustomFieldDefinition>();
    public DbSet<CustomFieldValue> CustomFieldValues => Set<CustomFieldValue>();
    public DbSet<CustomerContact> CustomerContacts => Set<CustomerContact>();
    public DbSet<CustomerTag> CustomerTags => Set<CustomerTag>();
    public DbSet<CustomerTagAssignment> CustomerTagAssignments => Set<CustomerTagAssignment>();
    public DbSet<CustomerSegment> CustomerSegments => Set<CustomerSegment>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SalesQuote> SalesQuotes => Set<SalesQuote>();
    public DbSet<SalesQuoteLine> SalesQuoteLines => Set<SalesQuoteLine>();
    public DbSet<ParkedSale> ParkedSales => Set<ParkedSale>();
    public DbSet<ParkedSaleLine> ParkedSaleLines => Set<ParkedSaleLine>();
    public DbSet<SalePayment> SalePayments => Set<SalePayment>();
    public DbSet<CustomerReceipt> CustomerReceipts => Set<CustomerReceipt>();
    public DbSet<CustomerAdvance> CustomerAdvances => Set<CustomerAdvance>();
    public DbSet<CustomerAdvanceApplication> CustomerAdvanceApplications => Set<CustomerAdvanceApplication>();
    public DbSet<SaleReturn> SaleReturns => Set<SaleReturn>();
    public DbSet<SaleReturnLine> SaleReturnLines => Set<SaleReturnLine>();
    public DbSet<TenantPaymentMethod> TenantPaymentMethods => Set<TenantPaymentMethod>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantPlan> TenantPlans => Set<TenantPlan>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<TenantSubscriptionInvoice> TenantSubscriptionInvoices => Set<TenantSubscriptionInvoice>();
    public DbSet<TenantSubscriptionPayment> TenantSubscriptionPayments => Set<TenantSubscriptionPayment>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<PurchaseRequestLine> PurchaseRequestLines => Set<PurchaseRequestLine>();
    public DbSet<SupplierInvoice> SupplierInvoices => Set<SupplierInvoice>();
    public DbSet<SupplierInvoiceLine> SupplierInvoiceLines => Set<SupplierInvoiceLine>();
    public DbSet<SupplierInvoiceAttachment> SupplierInvoiceAttachments => Set<SupplierInvoiceAttachment>();
    public DbSet<SupplierInvoiceAttachmentContent> SupplierInvoiceAttachmentContents => Set<SupplierInvoiceAttachmentContent>();
    public DbSet<SupplierCreditNote> SupplierCreditNotes => Set<SupplierCreditNote>();
    public DbSet<SupplierCreditNoteLine> SupplierCreditNoteLines => Set<SupplierCreditNoteLine>();
    public DbSet<SupplierCreditApplication> SupplierCreditApplications => Set<SupplierCreditApplication>();
    public DbSet<SupplierAdvance> SupplierAdvances => Set<SupplierAdvance>();
    public DbSet<SupplierAdvanceApplication> SupplierAdvanceApplications => Set<SupplierAdvanceApplication>();
    public DbSet<PurchaseReceiptBatch> PurchaseReceiptBatches => Set<PurchaseReceiptBatch>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<CashSession> CashSessions => Set<CashSession>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<CrmActivity> CrmActivities => Set<CrmActivity>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<PosRegister> PosRegisters => Set<PosRegister>();
    public DbSet<PosRegisterUser> PosRegisterUsers => Set<PosRegisterUser>();
    public DbSet<PosRegisterPaymentDestination> PosRegisterPaymentDestinations => Set<PosRegisterPaymentDestination>();
    public DbSet<PosOfflineDevice> PosOfflineDevices => Set<PosOfflineDevice>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<WarehouseStock> WarehouseStocks => Set<WarehouseStock>();
    public DbSet<InventoryAdjustment> InventoryAdjustments => Set<InventoryAdjustment>();
    public DbSet<ChartAccount> ChartAccounts => Set<ChartAccount>();
    public DbSet<BudgetAllocation> BudgetAllocations => Set<BudgetAllocation>();
    public DbSet<AccountingPeriodControl> AccountingPeriodControls => Set<AccountingPeriodControl>();
    public DbSet<CostCenter> CostCenters => Set<CostCenter>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<BankReconciliation> BankReconciliations => Set<BankReconciliation>();
    public DbSet<BankStatementLine> BankStatementLines => Set<BankStatementLine>();
    public DbSet<TenantAuditEvent> TenantAuditEvents => Set<TenantAuditEvent>();
    public DbSet<PlatformAuditEvent> PlatformAuditEvents => Set<PlatformAuditEvent>();
    public DbSet<AttachmentLegalHoldEvent> AttachmentLegalHoldEvents => Set<AttachmentLegalHoldEvent>();
    public DbSet<NcfSequence> NcfSequences => Set<NcfSequence>();
    public DbSet<ElectronicFiscalDocument> ElectronicFiscalDocuments => Set<ElectronicFiscalDocument>();
    public DbSet<ReceivedElectronicFiscalDocument> ReceivedElectronicFiscalDocuments => Set<ReceivedElectronicFiscalDocument>();
    public DbSet<ElectronicFiscalProfile> ElectronicFiscalProfiles => Set<ElectronicFiscalProfile>();
    public DbSet<ElectronicFiscalSequence> ElectronicFiscalSequences => Set<ElectronicFiscalSequence>();
    public DbSet<ElectronicFiscalCertificationAttempt> ElectronicFiscalCertificationAttempts => Set<ElectronicFiscalCertificationAttempt>();
    public DbSet<ReportFavorite> ReportFavorites => Set<ReportFavorite>();
    public DbSet<DashboardWidgetPreference> DashboardWidgetPreferences => Set<DashboardWidgetPreference>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ExpenseApprovalRequest> ExpenseApprovalRequests => Set<ExpenseApprovalRequest>();
    public DbSet<ExpenseApprovalAttachment> ExpenseApprovalAttachments => Set<ExpenseApprovalAttachment>();
    public DbSet<ExpenseApprovalAttachmentContent> ExpenseApprovalAttachmentContents => Set<ExpenseApprovalAttachmentContent>();
    public DbSet<RecurringExpenseSchedule> RecurringExpenseSchedules => Set<RecurringExpenseSchedule>();
    public DbSet<RecurringExpenseOccurrence> RecurringExpenseOccurrences => Set<RecurringExpenseOccurrence>();
    public Guid? CurrentTenantId { get; set; }
    public Guid? CurrentUserId { get; set; }

    public override int SaveChanges() => SaveChanges(acceptAllChangesOnSuccess: true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceAppendOnlyLegalHoldHistory();
        EnforceAppendOnlyPlatformAudit();
        EnforceTenantBoundary();
        var hasJournalChanges = HasJournalEntryChanges();
        using var ownedTransaction = hasJournalChanges && Database.CurrentTransaction is null
            ? Database.BeginTransaction(System.Data.IsolationLevel.Serializable)
            : null;
        var auditEntries = AppendAuditEvents();
        try
        {
            EnforceTenantBoundary();
            if (hasJournalChanges)
            {
                LockAccountingTenant();
                EnsureChangedEntriesAreInOpenPeriods();
            }
            var result = base.SaveChanges(acceptAllChangesOnSuccess);
            ownedTransaction?.Commit();
            return result;
        }
        catch
        {
            ownedTransaction?.Rollback();
            DetachPendingAuditEntries(auditEntries);
            throw;
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceAppendOnlyLegalHoldHistory();
        EnforceAppendOnlyPlatformAudit();
        EnforceTenantBoundary();
        var hasJournalChanges = HasJournalEntryChanges();
        var auditEntries = AppendAuditEvents();
        return SaveChangesWithAuditAsync(auditEntries, hasJournalChanges, acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task<int> SaveChangesWithAuditAsync(IReadOnlyList<TenantAuditEvent> auditEntries, bool hasJournalChanges,
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? ownedTransaction = null;
        try
        {
            EnforceTenantBoundary();
            if (hasJournalChanges)
            {
                if (Database.CurrentTransaction is null)
                    ownedTransaction = await Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
                await LockAccountingTenantAsync(cancellationToken);
                await EnsureChangedEntriesAreInOpenPeriodsAsync(cancellationToken);
            }
            var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (ownedTransaction is not null) await ownedTransaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            if (ownedTransaction is not null) await ownedTransaction.RollbackAsync(CancellationToken.None);
            DetachPendingAuditEntries(auditEntries);
            throw;
        }
        finally
        {
            if (ownedTransaction is not null) await ownedTransaction.DisposeAsync();
        }
    }

    private bool HasJournalEntryChanges() => ChangeTracker.Entries<JournalEntry>()
        .Any(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
        || ChangeTracker.Entries<JournalEntryLine>()
            .Any(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);

    private void LockAccountingTenant()
    {
        var tenantId = CurrentTenantId ?? throw new InvalidOperationException("La empresa activa es obligatoria para registrar asientos.");
        _ = QueryTenantLock(tenantId).SingleOrDefault()
            ?? throw new InvalidOperationException("La empresa activa no existe.");
    }

    private async Task LockAccountingTenantAsync(CancellationToken cancellationToken)
    {
        var tenantId = CurrentTenantId ?? throw new InvalidOperationException("La empresa activa es obligatoria para registrar asientos.");
        _ = await QueryTenantLock(tenantId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("La empresa activa no existe.");
    }

    private void EnsureChangedEntriesAreInOpenPeriods()
    {
        var dates = GetChangedJournalEntryDates();
        if (dates.Length == 0) return;
        var first = dates.Min();
        var last = dates.Max();
        var firstMonth = new DateOnly(first.Year, first.Month, 1);
        var lastMonth = new DateOnly(last.Year, last.Month, 1);
        var closedPeriods = QueryClosedAccountingPeriods(firstMonth, lastMonth).ToHashSet();
        ThrowIfAnyPeriodClosed(dates, closedPeriods);
    }

    private async Task EnsureChangedEntriesAreInOpenPeriodsAsync(CancellationToken cancellationToken)
    {
        var dates = await GetChangedJournalEntryDatesAsync(cancellationToken);
        if (dates.Length == 0) return;
        var first = dates.Min();
        var last = dates.Max();
        var firstMonth = new DateOnly(first.Year, first.Month, 1);
        var lastMonth = new DateOnly(last.Year, last.Month, 1);
        var closedPeriods = await QueryClosedAccountingPeriods(firstMonth, lastMonth).ToHashSetAsync(cancellationToken);
        ThrowIfAnyPeriodClosed(dates, closedPeriods);
    }

    private DateOnly[] GetChangedJournalEntryDates()
    {
        var dates = ChangedJournalEntryDates().ToList();
        var ids = ChangedJournalEntryLineIds();
        if (ids.Length > 0)
            dates.AddRange(JournalEntries.AsNoTracking().Where(entry => ids.Contains(entry.Id)).Select(entry => entry.EntryDate).ToArray());
        return dates.ToArray();
    }

    private async Task<DateOnly[]> GetChangedJournalEntryDatesAsync(CancellationToken cancellationToken)
    {
        var dates = ChangedJournalEntryDates().ToList();
        var ids = ChangedJournalEntryLineIds();
        if (ids.Length > 0)
            dates.AddRange(await JournalEntries.AsNoTracking().Where(entry => ids.Contains(entry.Id))
                .Select(entry => entry.EntryDate).ToArrayAsync(cancellationToken));
        return dates.ToArray();
    }

    private IEnumerable<DateOnly> ChangedJournalEntryDates() => ChangeTracker.Entries<JournalEntry>()
        .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
        .SelectMany(entry => entry.State == EntityState.Modified
            ? new[] { entry.Entity.EntryDate, entry.Property(x => x.EntryDate).OriginalValue }
            : new[] { entry.Entity.EntryDate });

    private Guid[] ChangedJournalEntryLineIds() => ChangeTracker.Entries<JournalEntryLine>()
        .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
        .SelectMany(entry => new[]
        {
            entry.Entity.JournalEntryId,
            entry.State == EntityState.Modified ? entry.Property(x => x.JournalEntryId).OriginalValue : Guid.Empty
        })
        .Where(id => id != Guid.Empty).Distinct().ToArray();

    internal IQueryable<Tenant> QueryTenantLock(Guid tenantId) =>
        Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").AsNoTracking();

    internal IQueryable<DateOnly> QueryClosedAccountingPeriods(DateOnly from, DateOnly to) =>
        AccountingPeriodControls.AsNoTracking()
            .Where(period => period.IsClosed && period.PeriodStart >= from && period.PeriodStart <= to)
            .Select(period => period.PeriodStart);

    private static void ThrowIfAnyPeriodClosed(IEnumerable<DateOnly> dates, HashSet<DateOnly> closedPeriods)
    {
        var closed = dates.Select(date => new DateOnly(date.Year, date.Month, 1)).FirstOrDefault(closedPeriods.Contains);
        if (closed != default)
            throw new DomainException($"El período contable de {closed.ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("es-DO"))} está cerrado. Reábrelo con un motivo antes de registrar o modificar asientos.");
    }

    private IReadOnlyList<TenantAuditEvent> AppendAuditEvents()
    {
        if (CurrentUserId is not { } actorUserId || actorUserId == Guid.Empty) return [];
        var changes = ChangeTracker.Entries<TenantEntity>()
            .Where(entry => entry.Entity is not TenantAuditEvent
                && CurrentTenantId == entry.Entity.TenantId
                && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(entry => CreateAuditChange(entry, entry.Entity.TenantId, entry.Entity.Id))
            .Concat(ChangeTracker.Entries<Tenant>().Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(entry => CreateAuditChange(entry, entry.Entity.Id, entry.Entity.Id)))
            .ToArray();
        if (changes.Length == 0) return [];

        var occurredAt = DateTimeOffset.UtcNow;
        var correlationId = System.Diagnostics.Activity.Current?.TraceId.ToString();
        var screen = System.Diagnostics.Activity.Current?.GetTagItem("http.route") as string;
        if (screen?.Contains("_blazor", StringComparison.OrdinalIgnoreCase) == true) screen = null;
        var auditEntries = new List<TenantAuditEvent>(changes.Length);
        foreach (var change in changes)
        {
            var auditEntry = new TenantAuditEvent(change.TenantId, actorUserId, null, change.Action, change.Module,
                screen, change.Name, change.Id, occurredAt, "Committed", null, null, correlationId,
                change.ChangedFieldsJson, change.ChangedValuesJson);
            auditEntries.Add(auditEntry);
            TenantAuditEvents.Add(auditEntry);
        }
        return auditEntries;
    }

    private static AuditChange CreateAuditChange(EntityEntry entry, Guid tenantId, Guid entityId)
    {
        var fields = entry.Properties.Where(property => property.Metadata.Name is not ("Id" or "TenantId" or "CreatedAtUtc" or "UpdatedAtUtc" or "Revision")
                && (entry.State != EntityState.Modified || property.IsModified))
            .Select(property => property.Metadata.Name).Distinct(StringComparer.Ordinal).Take(51).ToArray();
        if (fields.Length > 50) fields = [.. fields.Take(50), "(otros campos)"];
        var fieldsJson = fields.Length == 0 ? null : System.Text.Json.JsonSerializer.Serialize(fields);
        var values = entry.Properties.Where(property => property.Metadata.Name is not ("Id" or "TenantId" or "CreatedAtUtc" or "UpdatedAtUtc" or "Revision")
                && (entry.State != EntityState.Modified || property.IsModified))
            .Take(50)
            .Select(property =>
            {
                var beforeRedacted = false;
                var afterRedacted = false;
                var before = entry.State == EntityState.Added ? null : FormatAuditValue(property, property.OriginalValue, out beforeRedacted);
                var after = entry.State == EntityState.Deleted ? null : FormatAuditValue(property, property.CurrentValue, out afterRedacted);
                return new AuditFieldValueChange(property.Metadata.Name, before, after, beforeRedacted || afterRedacted);
            }).ToArray();
        var valuesJson = values.Length == 0 ? null : System.Text.Json.JsonSerializer.Serialize(values);
        if (valuesJson?.Length > 8000) valuesJson = null;
        var action = entry.State switch
        {
            EntityState.Added => AuditAction.Created,
            EntityState.Deleted => AuditAction.Deleted,
            _ => AuditAction.Updated
        };
        var module = entry.Metadata.ClrType.Namespace?.Split('.').LastOrDefault() ?? "General";
        return new AuditChange(tenantId, entityId, entry.Metadata.ClrType.Name, module, action, fieldsJson, valuesJson);
    }

    private static string? FormatAuditValue(PropertyEntry property, object? value, out bool redacted)
    {
        redacted = false;
        if (value is null) return null;
        if (value is string or Guid) { redacted = true; return null; }
        if (value.GetType().IsEnum) return value.ToString();
        if (value is DateOnly date) return date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (value is DateTime dateTime) return dateTime.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        if (value is DateTimeOffset dateTimeOffset) return dateTimeOffset.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        if (value is bool boolean) return boolean ? "true" : "false";
        if (value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal)
            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        redacted = true;
        return null;
    }

    private sealed record AuditFieldValueChange(string Field, string? Before, string? After, bool Redacted);
    private sealed record AuditChange(Guid TenantId, Guid Id, string Name, string Module, AuditAction Action,
        string? ChangedFieldsJson, string? ChangedValuesJson);

    private void DetachPendingAuditEntries(IReadOnlyList<TenantAuditEvent> auditEntries)
    {
        foreach (var auditEntry in auditEntries)
        {
            var entry = Entry(auditEntry);
            if (entry.State == EntityState.Added) entry.State = EntityState.Detached;
        }
    }

    private void EnforceAppendOnlyLegalHoldHistory()
    {
        if (ChangeTracker.Entries<AttachmentLegalHoldEvent>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("El historial de bloqueos legales es append-only y no admite cambios ni borrados.");
    }

    private void EnforceAppendOnlyPlatformAudit()
    {
        if (ChangeTracker.Entries<PlatformAuditEvent>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("La auditoría de plataforma es append-only y no admite cambios ni borrados.");
    }

    private void EnforceTenantBoundary()
    {
        foreach (var entry in ChangeTracker.Entries<TenantEntity>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (CurrentTenantId is not { } tenantId || entry.Entity.TenantId != tenantId)
                throw new InvalidOperationException("La operación intenta escribir datos fuera de la empresa activa.");
        }
    }

    private void ApplyTenantQueryFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : TenantEntity =>
        modelBuilder.Entity<TEntity>().HasQueryFilter(entity => CurrentTenantId != null && entity.TenantId == CurrentTenantId);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StoreDbContext).Assembly);
        ApplyTenantQueryFilter<Product>(modelBuilder);
        ApplyTenantQueryFilter<PriceList>(modelBuilder);
        ApplyTenantQueryFilter<ProductPrice>(modelBuilder);
        ApplyTenantQueryFilter<ProductCategory>(modelBuilder);
        ApplyTenantQueryFilter<TaxProfile>(modelBuilder);
        ApplyTenantQueryFilter<ReportTemplate>(modelBuilder);
        ApplyTenantQueryFilter<NcfSequence>(modelBuilder);
        ApplyTenantQueryFilter<ElectronicFiscalDocument>(modelBuilder);
        ApplyTenantQueryFilter<ElectronicFiscalProfile>(modelBuilder);
        ApplyTenantQueryFilter<ElectronicFiscalSequence>(modelBuilder);
        ApplyTenantQueryFilter<ElectronicFiscalCertificationAttempt>(modelBuilder);
        ApplyTenantQueryFilter<ReportFavorite>(modelBuilder);
        ApplyTenantQueryFilter<DashboardWidgetPreference>(modelBuilder);
        ApplyTenantQueryFilter<TenantSubscription>(modelBuilder);
        ApplyTenantQueryFilter<TenantSubscriptionInvoice>(modelBuilder);
        ApplyTenantQueryFilter<TenantSubscriptionPayment>(modelBuilder);
        ApplyTenantQueryFilter<Expense>(modelBuilder);
        ApplyTenantQueryFilter<ExpenseApprovalRequest>(modelBuilder);
        ApplyTenantQueryFilter<ExpenseApprovalAttachment>(modelBuilder);
        ApplyTenantQueryFilter<ExpenseApprovalAttachmentContent>(modelBuilder);
        ApplyTenantQueryFilter<RecurringExpenseSchedule>(modelBuilder);
        ApplyTenantQueryFilter<RecurringExpenseOccurrence>(modelBuilder);
        ApplyTenantQueryFilter<SupplierInvoiceAttachment>(modelBuilder);
        ApplyTenantQueryFilter<SupplierInvoiceAttachmentContent>(modelBuilder);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
        modelBuilder.Entity<ApplicationUser>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Tenant>(entity =>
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
        });

        modelBuilder.Entity<TenantPaymentMethod>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Instructions).HasMaxLength(300);
            entity.Property(x => x.AccountLabel).HasMaxLength(120);
            entity.Property(x => x.AccountReference).HasMaxLength(100);
            entity.Property(x => x.QrPayload).HasMaxLength(2000);
            entity.Property(x => x.Type).HasConversion<int>();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<TenantAuditEvent>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.OccurredAtUtc, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.OccurredAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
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
        });

        modelBuilder.Entity<PlatformAuditEvent>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.OccurredAtUtc, x.Id });
            entity.HasIndex(x => new { x.ActorUserId, x.OccurredAtUtc });
            entity.Property(x => x.ActorUserId).IsRequired();
            entity.Property(x => x.EventCode).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ResourceType).HasMaxLength(120).IsRequired();
            entity.Property(x => x.CorrelationId).HasMaxLength(64);
            entity.Property(x => x.OccurredAtUtc).IsRequired();
        });

        modelBuilder.Entity<AttachmentLegalHoldEvent>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.AttachmentKind, x.AttachmentId, x.OccurredAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.AttachmentKind).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ParentNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(180).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            entity.Property(x => x.OccurredAtUtc).IsRequired();
            entity.Property(x => x.AttachmentRevision).IsRequired();
        });

        modelBuilder.Entity<NcfSequence>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Type, x.IsActive, x.ValidThrough });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Type).HasMaxLength(3).IsRequired();
            entity.Property(x => x.FirstNumber).HasColumnType("bigint");
            entity.Property(x => x.LastNumber).HasColumnType("bigint");
            entity.Property(x => x.NextNumber).HasColumnType("bigint");
            entity.Property(x => x.ValidThrough).HasColumnType("date");
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.Ignore(x => x.IsExhausted);
            entity.Ignore(x => x.Remaining);
        });

        modelBuilder.Entity<ElectronicFiscalDocument>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SaleId });
            entity.HasIndex(x => new { x.TenantId, x.SaleReturnId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.ENcf }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.SubmittedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.SaleId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SaleReturn>().WithMany().HasForeignKey(x => new { x.TenantId, x.SaleReturnId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.DocumentType).HasMaxLength(2).IsRequired();
            entity.Property(x => x.ENcf).HasMaxLength(13).IsRequired();
            entity.Property(x => x.Environment).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.IsConsumerSummary).HasDefaultValue(false);
            entity.Property(x => x.UnsignedXml).HasColumnType("longtext").IsRequired();
            entity.Property(x => x.SignedXml).HasColumnType("longtext");
            entity.Property(x => x.SubmissionXml).HasColumnType("longtext");
            entity.Property(x => x.TrackId).HasMaxLength(120);
            entity.Property(x => x.ResponseCode).HasMaxLength(80);
            entity.Property(x => x.ResponseMessage).HasMaxLength(2000);
        });

        modelBuilder.Entity<ElectronicFiscalProfile>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => x.TenantId).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Environment).HasConversion<int>();
            entity.Property(x => x.EncryptedCertificate).HasColumnType("longtext").IsRequired();
            entity.Property(x => x.EncryptedCertificatePassword).HasMaxLength(4096).IsRequired();
            entity.Property(x => x.CertificateThumbprint).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<ReceivedElectronicFiscalDocument>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.XmlSha256 }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.DocumentType, x.IssuerRnc, x.ElectronicNcf, x.ReceivedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ElectronicFiscalDocument>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.RelatedIssuedDocumentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.DocumentType).HasMaxLength(5).IsRequired();
            entity.Property(x => x.IssuerRnc).HasMaxLength(11).IsRequired();
            entity.Property(x => x.BuyerRnc).HasMaxLength(11).IsRequired();
            entity.Property(x => x.ElectronicNcf).HasMaxLength(13).IsRequired();
            entity.Property(x => x.XmlSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.RelatedIssuedDocumentId);
            entity.Property(x => x.SignedXml).HasColumnType("longtext").IsRequired();
            entity.Property(x => x.SignedAcknowledgementXml).HasColumnType("longtext");
            entity.Property(x => x.ReceivedAtUtc).IsRequired();
        });

        modelBuilder.Entity<ElectronicFiscalSequence>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.DocumentType, x.IsActive, x.ValidThrough });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.DocumentType).HasMaxLength(2).IsRequired();
            entity.Property(x => x.FirstNumber).HasColumnType("bigint");
            entity.Property(x => x.LastNumber).HasColumnType("bigint");
            entity.Property(x => x.NextNumber).HasColumnType("bigint");
            entity.Property(x => x.ValidThrough).HasColumnType("date");
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
            entity.Ignore(x => x.IsExhausted);
            entity.Ignore(x => x.Remaining);
        });

        modelBuilder.Entity<ElectronicFiscalCertificationAttempt>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.TrackId });
            entity.HasIndex(x => new { x.TenantId, x.XmlSha256 }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.ScenarioName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.DocumentType).HasMaxLength(5).IsRequired();
            entity.Property(x => x.XmlSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.TrackId).HasMaxLength(120);
            entity.Property(x => x.ResponseCode).HasMaxLength(80);
            entity.Property(x => x.ResponseMessage).HasMaxLength(2000);
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<ReportFavorite>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.ReportKey }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.ReportKey).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<DashboardWidgetPreference>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.WidgetKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.SortOrder }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.WidgetKey).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<Expense>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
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
        });

        modelBuilder.Entity<ExpenseApprovalRequest>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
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
        });

        modelBuilder.Entity<ExpenseApprovalAttachment>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
        });

        modelBuilder.Entity<ExpenseApprovalAttachmentContent>(entity =>
        {
            entity.HasKey(x => x.Id); entity.HasIndex(x => new { x.TenantId, x.AttachmentId }).IsUnique();
            entity.Property(x => x.Content).HasColumnType("longblob").IsRequired();
            entity.HasOne<ExpenseApprovalAttachment>().WithOne().HasForeignKey<ExpenseApprovalAttachmentContent>(x => new { x.TenantId, x.AttachmentId })
                .HasPrincipalKey<ExpenseApprovalAttachment>(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
        });

        modelBuilder.Entity<RecurringExpenseSchedule>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired(); entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Subtotal).HasPrecision(14, 2); entity.Property(x => x.Recurrence).HasConversion<int>();
            entity.Property(x => x.StartsOn).HasColumnType("date"); entity.Property(x => x.EndsOn).HasColumnType("date"); entity.Property(x => x.NextDueOn).HasColumnType("date");
        });
        modelBuilder.Entity<RecurringExpenseOccurrence>(entity =>
        {
            entity.HasKey(x => x.Id); entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.ScheduleId, x.DueOn }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.ResolvedAtUtc, x.DueOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Schedule).WithMany().HasForeignKey(x => new { x.TenantId, x.ScheduleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Expense>().WithMany().HasForeignKey(x => new { x.TenantId, x.ExpenseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.DueOn).HasColumnType("date"); entity.Property(x => x.Resolution).HasMaxLength(16);
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.IsActive, x.FirstName, x.LastName });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.LastName).HasMaxLength(100);
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(40);
            entity.Property(x => x.Company).HasMaxLength(160);
            entity.Property(x => x.TaxIdentifier).HasMaxLength(30);
            entity.Property(x => x.BillingAddress).HasMaxLength(240);
            entity.Property(x => x.City).HasMaxLength(100);
            entity.Property(x => x.Province).HasMaxLength(100);
            entity.Property(x => x.PostalCode).HasMaxLength(20);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.LifetimeValue).HasPrecision(14, 2);
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<CustomFieldDefinition>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.EntityType, x.Code }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.EntityType, x.IsActive, x.Name });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.EntityType).HasConversion<int>();
            entity.Property(x => x.Code).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.DataType).HasConversion<int>();
            entity.Property(x => x.OptionsJson).HasMaxLength(5000);
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<CustomFieldValue>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.EntityType, x.RecordId, x.DefinitionId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.DefinitionId, x.RecordId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CustomFieldDefinition>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefinitionId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.EntityType).HasConversion<int>();
            entity.Property(x => x.Value).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<CustomerContact>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.IsActive, x.Name });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(100);
            entity.Property(x => x.Email).HasMaxLength(254);
            entity.Property(x => x.Phone).HasMaxLength(40);
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<CustomerTag>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Name).HasMaxLength(40).IsRequired();
            entity.Property(x => x.NormalizedName).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Color).HasConversion<int>();
        });

        modelBuilder.Entity<CustomerTagAssignment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CustomerTagId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CustomerTagId, x.CustomerId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<CustomerTag>().WithMany().HasForeignKey(x => x.CustomerTagId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
        });

        modelBuilder.Entity<CustomerSegment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.RequiredTagId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CustomerTag>().WithMany().HasForeignKey(x => x.RequiredTagId).OnDelete(DeleteBehavior.SetNull);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.MinimumLifetimeValue).HasPrecision(14, 2);
            entity.Property(x => x.MaximumLifetimeValue).HasPrecision(14, 2);
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<Sale>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.FiscalNcf }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SalesQuoteId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.ParkedSaleId }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesQuote>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesQuoteId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ParkedSale>().WithMany().HasForeignKey(x => new { x.TenantId, x.ParkedSaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PriceList>().WithMany().HasForeignKey(x => new { x.TenantId, x.PriceListId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
            entity.Property(x => x.FiscalNcfType).HasMaxLength(3);
            entity.Property(x => x.FiscalNcf).HasMaxLength(11);
            entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.IdempotencyKey).IsRequired(false);
            entity.Property(x => x.CustomerName).HasMaxLength(220).IsRequired();
            entity.Property(x => x.SellerName).HasMaxLength(160);
            entity.Property(x => x.PriceListName).HasMaxLength(80);
            entity.HasIndex(x => new { x.TenantId, x.SellerUserId, x.CreatedAtUtc });
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Ignore(x => x.GrossSubtotal);
            entity.Ignore(x => x.DiscountAmount);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany<SaleLine>(nameof(Sale.Lines)).WithOne().HasForeignKey(line => line.SaleId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(Sale.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany<SalePayment>(nameof(Sale.Payments)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Navigation(nameof(Sale.Payments)).UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany<CustomerReceipt>(nameof(Sale.Receipts)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Navigation(nameof(Sale.Receipts)).UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany<SaleReturn>(nameof(Sale.Returns)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Navigation(nameof(Sale.Returns)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ParkedSale>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.RegisterCode, x.Status, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CustomerName).HasMaxLength(220).IsRequired();
            entity.Property(x => x.SellerName).HasMaxLength(160);
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
            entity.HasMany<ParkedSaleLine>(nameof(ParkedSale.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.ParkedSaleId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(ParkedSale.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ParkedSaleLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.ParkedSaleId });
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        });

        modelBuilder.Entity<SalesQuote>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.Status, x.ValidUntil });
            entity.HasIndex(x => new { x.TenantId, x.ConvertedSaleId }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.ConvertedSaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.CustomerName).HasMaxLength(220).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
            entity.HasMany<SalesQuoteLine>(nameof(SalesQuote.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.SalesQuoteId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(SalesQuote.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SalesQuoteLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.SalesQuoteId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.Ignore(x => x.TaxAmount);
        });

        modelBuilder.Entity<SaleReturn>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.FiscalNcf }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SaleId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
            entity.Property(x => x.FiscalNcf).HasMaxLength(11);
            entity.Property(x => x.ModifiedFiscalNcf).HasMaxLength(11);
            entity.Property(x => x.PaymentMethodName).HasMaxLength(80);
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.Property(x => x.ReceivableCredit).HasPrecision(14, 2);
            entity.Property(x => x.RefundAmount).HasPrecision(14, 2);
            entity.HasMany<SaleReturnLine>(nameof(SaleReturn.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleReturnId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Navigation(nameof(SaleReturn.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SaleReturnLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.SaleLineId });
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SaleLine>().WithMany().HasForeignKey(x => x.SaleLineId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
            entity.Property(x => x.DiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m);
            entity.Property(x => x.DiscountAmount).HasPrecision(14, 2).HasDefaultValue(0m);
            entity.Property(x => x.UnitCost).HasPrecision(14, 4);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.CostTotal).HasPrecision(14, 2);
        });

        modelBuilder.Entity<CustomerReceipt>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.MethodName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.MethodType).HasConversion<int>();
            entity.Property(x => x.Reference).HasMaxLength(120);
            entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<CustomerAdvance>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.IssuedOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.CustomerName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.MethodName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.MethodType).HasConversion<int>();
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.Reference).HasMaxLength(120);
            entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<CustomerAdvanceApplication>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CustomerAdvanceId });
            entity.HasIndex(x => new { x.TenantId, x.SaleId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CustomerAdvance>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerAdvanceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.SaleId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.RequestFingerprint).HasMaxLength(256).IsRequired();
        });

        modelBuilder.Entity<SaleLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
            entity.Property(x => x.DiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m);
            entity.Property(x => x.DiscountAmount).HasPrecision(14, 2).HasDefaultValue(0m);
            entity.Property(x => x.UnitCost).HasPrecision(14, 4).HasDefaultValue(0m);
            entity.Property(x => x.UncostedQuantity).HasDefaultValue(0);
            entity.Ignore(x => x.GrossLineTotal);
            entity.Ignore(x => x.CostedQuantity);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.Ignore(x => x.TaxAmount);
        });

        modelBuilder.Entity<SalePayment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.SaleId });
            entity.HasIndex(x => new { x.TenantId, x.PaymentMethodId, x.Type });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BankAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.BankAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.MethodName).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(120);
            entity.Property(x => x.BankAccountName).HasMaxLength(120);
            entity.Property(x => x.Type).HasConversion<int>();
            entity.Property(x => x.Amount).HasPrecision(14, 2);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Name });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.TaxIdentifier).HasMaxLength(40);
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PurchaseRequestId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(100);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.HasOne<PurchaseRequest>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseRequestId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany<PurchaseOrderLine>(nameof(PurchaseOrder.Lines)).WithOne()
                .HasForeignKey(line => new { line.TenantId, line.PurchaseOrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(PurchaseOrder.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<PurchaseOrderLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitCost).HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        });

        modelBuilder.Entity<PurchaseRequest>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Justification).HasMaxLength(1000);
            entity.Property(x => x.DecisionNote).HasMaxLength(500);
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.Revision).IsConcurrencyToken();
            entity.HasMany<PurchaseRequestLine>(nameof(PurchaseRequest.Lines)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.PurchaseRequestId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(PurchaseRequest.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<PurchaseRequestLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.PurchaseRequestId });
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.EstimatedUnitCost).HasPrecision(12, 2);
        });

        modelBuilder.Entity<SupplierInvoice>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierId, x.InvoiceNumber }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.IssuedOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.PurchaseOrderNumber).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.InvoiceNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(160);
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.HasMany<SupplierInvoiceLine>(nameof(SupplierInvoice.Lines)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(SupplierInvoice.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany<SupplierInvoiceAttachment>(nameof(SupplierInvoice.Attachments)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(SupplierInvoice.Attachments)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SupplierInvoiceAttachment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.Property(x => x.FileName).HasMaxLength(180).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.SizeBytes).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.LegalHoldReason).HasMaxLength(500);
            entity.Property(x => x.LegalHoldReleaseReason).HasMaxLength(500);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupplierInvoiceAttachmentContent>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.AttachmentId }).IsUnique();
            entity.Property(x => x.Content).HasColumnType("longblob").IsRequired();
            entity.HasOne<SupplierInvoiceAttachment>().WithOne().HasForeignKey<SupplierInvoiceAttachmentContent>(
                    x => new { x.TenantId, x.AttachmentId })
                .HasPrincipalKey<SupplierInvoiceAttachment>(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupplierInvoiceLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.SupplierInvoiceId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderLineId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitCost).HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        });

        modelBuilder.Entity<SupplierCreditNote>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierId, x.CreditNoteNumber }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId, x.IssuedOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.PurchaseOrderNumber).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.InvoiceNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.CreditNoteNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.RequestFingerprint).HasMaxLength(12000).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(160);
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.Property(x => x.AppliedToInvoiceAmount).HasPrecision(14, 2);
            entity.Property(x => x.UnappliedAmount).HasPrecision(14, 2);
            entity.HasMany<SupplierCreditNoteLine>(nameof(SupplierCreditNote.Lines)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.SupplierCreditNoteId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(SupplierCreditNote.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SupplierCreditNoteLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.SupplierCreditNoteId });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceLineId });
            entity.HasOne<SupplierInvoiceLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId, x.SupplierInvoiceLineId })
                .HasPrincipalKey(x => new { x.TenantId, x.SupplierInvoiceId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderLineId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitCost).HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        });

        modelBuilder.Entity<SupplierCreditApplication>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierCreditNoteId });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierCreditNote>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierCreditNoteId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.RequestFingerprint).HasMaxLength(256).IsRequired();
        });

        modelBuilder.Entity<SupplierAdvance>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierId, x.IssuedOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PaidByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.Method).HasConversion<int>();
            entity.Property(x => x.Reference).HasMaxLength(100);
            entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<SupplierAdvanceApplication>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierAdvanceId });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierAdvance>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierAdvanceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.RequestFingerprint).HasMaxLength(256).IsRequired();
        });

        modelBuilder.Entity<PurchaseReceiptBatch>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.RequestFingerprint).HasMaxLength(12000).IsRequired();
        });

        modelBuilder.Entity<InventoryMovement>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.ProductId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<CashSession>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.RegisterCode, x.Status });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PosRegister>().WithMany().HasForeignKey(x => new { x.TenantId, x.RegisterCode })
                .HasPrincipalKey(x => new { x.TenantId, x.Code }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
            entity.Property(x => x.OpeningFloat).HasPrecision(14, 2);
            entity.Property(x => x.ExpectedCash).HasPrecision(14, 2);
            entity.Property(x => x.CountedCash).HasPrecision(14, 2);
        });

        modelBuilder.Entity<PosRegister>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Code });
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DefaultSellerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PriceList>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefaultPriceListId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefaultCostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefaultPaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.SaleNumberPrefix).HasMaxLength(48).IsRequired();
            entity.Property(x => x.ReturnNumberPrefix).HasMaxLength(48).IsRequired();
            entity.Property(x => x.CashReceiptNumberPrefix).HasMaxLength(48).IsRequired();
            entity.Property(x => x.CashExpenseNumberPrefix).HasMaxLength(48).IsRequired();
            entity.Property(x => x.ReceiptLegalName).HasMaxLength(120);
            entity.Property(x => x.ReceiptTaxIdentifier).HasMaxLength(50);
            entity.Property(x => x.ReceiptBusinessPhone).HasMaxLength(40);
            entity.Property(x => x.ReceiptBusinessAddress).HasMaxLength(240);
            entity.Property(x => x.ReceiptHeader).HasMaxLength(500);
            entity.Property(x => x.ReceiptFooter).HasMaxLength(500);
            entity.OwnsOne(x => x.ReceiptLayout, layout =>
            {
                layout.Property(x => x.PaperWidthMm).HasColumnName("ReceiptLayoutPaperWidthMm");
                layout.Property(x => x.Design).HasColumnName("ReceiptLayoutDesign").HasMaxLength(16);
                layout.Property(x => x.CompactLineSpacing).HasColumnName("ReceiptLayoutCompactLineSpacing");
                layout.Property(x => x.FontFamily).HasColumnName("ReceiptLayoutFontFamily").HasMaxLength(16);
                layout.Property(x => x.FontSize).HasColumnName("ReceiptLayoutFontSize");
                layout.Property(x => x.MarginLeftMm).HasColumnName("ReceiptLayoutMarginLeftMm");
                layout.Property(x => x.MarginRightMm).HasColumnName("ReceiptLayoutMarginRightMm");
                layout.Property(x => x.ShowCustomer).HasColumnName("ReceiptLayoutShowCustomer");
                layout.Property(x => x.ShowSku).HasColumnName("ReceiptLayoutShowSku");
                layout.Property(x => x.ShowTax).HasColumnName("ReceiptLayoutShowTax");
                layout.Property(x => x.ShowUnitPrice).HasColumnName("ReceiptLayoutShowUnitPrice");
                layout.Property(x => x.ShowLineTotals).HasColumnName("ReceiptLayoutShowLineTotals");
                layout.Ignore(x => x.HasOverrides);
            });
            entity.Navigation(x => x.ReceiptLayout).IsRequired();
            entity.Property(x => x.SaleNextNumber).HasDefaultValue(1L);
            entity.Property(x => x.ReturnNextNumber).HasDefaultValue(1L);
            entity.Property(x => x.CashReceiptNextNumber).HasDefaultValue(1L);
            entity.Property(x => x.CashExpenseNextNumber).HasDefaultValue(1L);
            entity.Property(x => x.NumberWidth).HasDefaultValue(6);
            entity.HasIndex(x => new { x.TenantId, x.DefaultSellerUserId });
            entity.HasIndex(x => new { x.TenantId, x.DefaultPriceListId });
            entity.HasIndex(x => new { x.TenantId, x.DefaultCostCenterId });
            entity.HasIndex(x => new { x.TenantId, x.DefaultPaymentMethodId });
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
            entity.Navigation(x => x.AuthorizedUsers).HasField("_authorizedUsers").UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.Navigation(x => x.PaymentDestinations).HasField("_paymentDestinations").UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<PosRegisterUser>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.RegisterId, x.UserId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.RegisterId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PosRegister>().WithMany(x => x.AuthorizedUsers)
                .HasForeignKey(x => new { x.TenantId, x.RegisterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
        });

        modelBuilder.Entity<PosRegisterPaymentDestination>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.RegisterId, x.PaymentMethodId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.BankAccountId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PosRegister>().WithMany(x => x.PaymentDestinations)
                .HasForeignKey(x => new { x.TenantId, x.RegisterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BankAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.BankAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
        });

        modelBuilder.Entity<PosOfflineDevice>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.DeviceId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.IsActive });
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.Fingerprint }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Label).HasMaxLength(80).IsRequired();
            entity.Property(x => x.PublicKey).HasMaxLength(1024).IsRequired();
            entity.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(1L);
        });

        modelBuilder.Entity<Warehouse>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasAlternateKey(x => new { x.TenantId, x.Code });
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<WarehouseStock>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.ProductId }).IsUnique();
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<InventoryAdjustment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.CounterAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ProductSku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.WarehouseName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.ActorName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.CountedQuantity);
            entity.Property(x => x.UnitCost).HasPrecision(14, 4);
            entity.Property(x => x.ValuationAmount).HasPrecision(14, 2);
            entity.Property(x => x.Reason).HasMaxLength(240).IsRequired();
            entity.Property(x => x.CounterAccountCode).HasMaxLength(20).IsRequired();
            entity.Property(x => x.CounterAccountName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.JournalEntryNumber).HasMaxLength(40);
        });

        modelBuilder.Entity<AccountingPeriodControl>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.PeriodStart }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.CloseReason).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ReopenReason).HasMaxLength(500);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<ChartAccount>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Code).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(240);
            entity.Property(x => x.Type).HasConversion<int>();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<BudgetAllocation>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
            entity.Property(x => x.AccountName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.CostCenterCode).HasMaxLength(24);
            entity.Property(x => x.CostCenterName).HasMaxLength(120);
            entity.Property(x => x.ScopeKey).HasMaxLength(32).IsRequired();
            entity.Property(x => x.PlannedAmount).HasPrecision(14, 2);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<CostCenter>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Code).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(240);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<BankAccount>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.LedgerAccountId }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Institution).HasMaxLength(100).IsRequired();
            entity.Property(x => x.AccountSuffix).HasMaxLength(4);
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<JournalEntry>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.EntryDate, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceId }).IsUnique();
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
            entity.Property(x => x.SourceType).HasMaxLength(40);
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.TotalDebit).HasPrecision(14, 2);
            entity.Property(x => x.TotalCredit).HasPrecision(14, 2);
            entity.HasMany<JournalEntryLine>(nameof(JournalEntry.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.JournalEntryId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(JournalEntry.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<JournalEntryLine>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.CostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
            entity.Property(x => x.AccountName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Debit).HasPrecision(14, 2);
            entity.Property(x => x.Credit).HasPrecision(14, 2);
            entity.Property(x => x.Memo).HasMaxLength(160);
            entity.Property(x => x.CostCenterCode).HasMaxLength(24);
            entity.Property(x => x.CostCenterName).HasMaxLength(120);
        });

        modelBuilder.Entity<BankReconciliation>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.StatementNumber).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.OpeningBalance).HasPrecision(14, 2);
            entity.Property(x => x.ClosingBalance).HasPrecision(14, 2);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        });

        modelBuilder.Entity<BankStatementLine>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Description).HasMaxLength(180).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.Reference).HasMaxLength(120);
        });

        modelBuilder.Entity<CashMovement>(entity =>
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
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.Description).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<Opportunity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Stage, x.ExpectedCloseDate });
            entity.HasIndex(x => new { x.TenantId, x.AssignedToUserId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.ExpectedValue).HasPrecision(14, 2);
            entity.Property(x => x.Stage).HasConversion<int>();
        });

        modelBuilder.Entity<CrmActivity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.OccurredAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.Kind, x.DueAtUtc, x.CompletedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.AssignedToUserId, x.Kind, x.DueAtUtc, x.CompletedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Opportunity>().WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Kind).HasConversion<int>();
            entity.Property(x => x.Subject).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(2000);
        });

        modelBuilder.Entity<SupplierPayment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.HasIndex(x => new { x.TenantId, x.LedgerAccountId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrder>().WithMany(nameof(PurchaseOrder.Payments)).HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PaidByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(x => CurrentTenantId != null && x.TenantId == CurrentTenantId);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.Method).HasConversion<int>();
            entity.Property(x => x.Reference).HasMaxLength(100);
            entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        });

        // Oracle's MySQL EF provider reads DATE columns as DateTime. Keep the
        // domain model's DateOnly semantics while converting at the provider edge.
        var dateOnlyConverter = new ValueConverter<DateOnly, DateTime>(
            value => value.ToDateTime(TimeOnly.MinValue),
            value => DateOnly.FromDateTime(value));
        var nullableDateOnlyConverter = new ValueConverter<DateOnly?, DateTime?>(
            value => value.HasValue ? value.Value.ToDateTime(TimeOnly.MinValue) : null,
            value => value.HasValue ? DateOnly.FromDateTime(value.Value) : null);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        foreach (var property in entityType.GetProperties())
        {
            if (property.ClrType == typeof(DateOnly))
            {
                property.SetValueConverter(dateOnlyConverter);
                property.SetColumnType("date");
            }
            else if (Nullable.GetUnderlyingType(property.ClrType) == typeof(DateOnly))
            {
                property.SetValueConverter(nullableDateOnlyConverter);
                property.SetColumnType("date");
            }
        }
    }
}
