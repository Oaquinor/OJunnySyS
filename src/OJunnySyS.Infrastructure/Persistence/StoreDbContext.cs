using OJunnySyS.Domain.Cooperatives;
using OJunnySyS.Domain.HumanResources;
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
    public DbSet<CooperativeMember> CooperativeMembers => Set<CooperativeMember>();
    public DbSet<CooperativeAccount> CooperativeAccounts => Set<CooperativeAccount>();
    public DbSet<CooperativeMovement> CooperativeMovements => Set<CooperativeMovement>();
    public DbSet<CooperativeLoanRequest> CooperativeLoanRequests => Set<CooperativeLoanRequest>();
    public DbSet<CooperativeMemberBankAccount> CooperativeMemberBankAccounts => Set<CooperativeMemberBankAccount>();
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
    public DbSet<SalesInvoiceDraft> SalesInvoiceDrafts => Set<SalesInvoiceDraft>();
    public DbSet<DeliveryNote> DeliveryNotes => Set<DeliveryNote>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SalesQuote> SalesQuotes => Set<SalesQuote>();
    public DbSet<SalesQuoteLine> SalesQuoteLines => Set<SalesQuoteLine>();
    public DbSet<OJunnySyS.Domain.Education.TrainingCourse> TrainingCourses => Set<OJunnySyS.Domain.Education.TrainingCourse>();
    public DbSet<OJunnySyS.Domain.Education.TrainingCohort> TrainingCohorts => Set<OJunnySyS.Domain.Education.TrainingCohort>();
    public DbSet<OJunnySyS.Domain.Education.TrainingEnrollment> TrainingEnrollments => Set<OJunnySyS.Domain.Education.TrainingEnrollment>();
    public DbSet<OJunnySyS.Domain.RealEstate.PropertyListing> PropertyListings => Set<OJunnySyS.Domain.RealEstate.PropertyListing>();
    public DbSet<OJunnySyS.Domain.Workshop.ServiceOrder> ServiceOrders => Set<OJunnySyS.Domain.Workshop.ServiceOrder>();
    public DbSet<OJunnySyS.Domain.Inventory.ManufacturingOrder> ManufacturingOrders => Set<OJunnySyS.Domain.Inventory.ManufacturingOrder>();
    public DbSet<OJunnySyS.Domain.Restaurant.DiningRecipe> DiningRecipes => Set<OJunnySyS.Domain.Restaurant.DiningRecipe>();
    public DbSet<OJunnySyS.Domain.Restaurant.DiningOrder> DiningOrders => Set<OJunnySyS.Domain.Restaurant.DiningOrder>();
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
    public DbSet<ReplenishmentMinimum> ReplenishmentMinimums => Set<ReplenishmentMinimum>();
    public DbSet<WarehouseStock> WarehouseStocks => Set<WarehouseStock>();
    public DbSet<InventoryAdjustment> InventoryAdjustments => Set<InventoryAdjustment>();
    public DbSet<InventoryTransfer> InventoryTransfers => Set<InventoryTransfer>();
    public DbSet<ChartAccount> ChartAccounts => Set<ChartAccount>();
    public DbSet<BudgetAllocation> BudgetAllocations => Set<BudgetAllocation>();
    public DbSet<FixedAssetApproval> FixedAssetApprovals => Set<FixedAssetApproval>();
    public DbSet<FixedAsset> FixedAssets => Set<FixedAsset>();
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
    public DbSet<InterviewRevision> InterviewRevisions => Set<InterviewRevision>();
    public DbSet<SelectionWorkflow> SelectionWorkflows => Set<SelectionWorkflow>();
    public DbSet<StaffingRequest> StaffingRequests => Set<StaffingRequest>();
    public DbSet<SelectionEvidence> SelectionEvidence => Set<SelectionEvidence>();
    public DbSet<Vacancy> Vacancies => Set<Vacancy>();
    public DbSet<Candidacy> Candidacies => Set<Candidacy>();
    public DbSet<HiringEvent> HiringEvents => Set<HiringEvent>();
    public DbSet<PayrollEmployee> PayrollEmployees => Set<PayrollEmployee>();
    public DbSet<PayrollAccrual> PayrollAccruals => Set<PayrollAccrual>();
    public DbSet<PayrollAdjustment> PayrollAdjustments => Set<PayrollAdjustment>();
    public DbSet<EmployeeDraft> EmployeeDrafts => Set<EmployeeDraft>();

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
        // After the tenant lock, read the latest committed controls even when the
        // caller already established a REPEATABLE READ snapshot before closing.
        AccountingPeriodControls.FromSqlInterpolated($"""
            SELECT * FROM AccountingPeriodControls
            WHERE TenantId = {CurrentTenantId} AND PeriodStart BETWEEN {from} AND {to}
              AND IsClosed = 1 FOR UPDATE
            """).AsNoTracking()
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
        if (ChangeTracker.Entries<FixedAssetApproval>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new DomainException("La aprobación contable del activo conserva su historial; no puede modificarse ni eliminarse.");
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
        ApplyTenantQueryFilter<InterviewRevision>(modelBuilder);
        modelBuilder.Entity<InterviewRevision>().HasIndex(x => new { x.TenantId, x.CandidacyId, x.Sequence }).IsUnique();
        modelBuilder.Entity<InterviewRevision>().HasOne<Candidacy>().WithMany().HasForeignKey(x => new { x.TenantId, x.CandidacyId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        ApplyTenantQueryFilter<SelectionWorkflow>(modelBuilder);
        modelBuilder.Entity<SelectionWorkflow>().HasIndex(x => new { x.TenantId, x.VacancyId, x.Version }).IsUnique();
        modelBuilder.Entity<SelectionWorkflow>().HasOne<Vacancy>().WithMany().HasForeignKey(x => new { x.TenantId, x.VacancyId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        ApplyTenantQueryFilter<StaffingRequest>(modelBuilder);
        ApplyTenantQueryFilter<SelectionEvidence>(modelBuilder);
        modelBuilder.Entity<StaffingRequest>().HasIndex(x => new { x.TenantId, x.VacancyId }).IsUnique();
        modelBuilder.Entity<StaffingRequest>().Property(x => x.Title).HasMaxLength(120);
        modelBuilder.Entity<StaffingRequest>().HasIndex(x => new { x.TenantId, x.GroupId, x.Title }).IsUnique();
        modelBuilder.Entity<StaffingRequest>().HasOne<Vacancy>().WithMany().HasForeignKey(x => new { x.TenantId, x.VacancyId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<SelectionEvidence>().HasOne<Candidacy>().WithMany().HasForeignKey(x => new { x.TenantId, x.CandidacyId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<SelectionEvidence>().Property(x => x.ProtectedFile).HasColumnType("longblob");
        ApplyTenantQueryFilter<Vacancy>(modelBuilder);
        ApplyTenantQueryFilter<Candidacy>(modelBuilder);
        ApplyTenantQueryFilter<HiringEvent>(modelBuilder);
        ApplyTenantQueryFilter<EmployeeDraft>(modelBuilder);
        ApplyTenantQueryFilter<PayrollEmployee>(modelBuilder);
        ApplyTenantQueryFilter<PayrollAccrual>(modelBuilder);
        ApplyTenantQueryFilter<PayrollAdjustment>(modelBuilder);
        var employee = modelBuilder.Entity<PayrollEmployee>();
        employee.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        employee.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        employee.Property(x => x.Code).HasMaxLength(24);
        employee.Property(x => x.Name).HasMaxLength(120);
        employee.Property(x => x.DailyRate).HasPrecision(14, 2);
        var accrual = modelBuilder.Entity<PayrollAccrual>();
        accrual.HasOne<PayrollEmployee>().WithMany().HasForeignKey(x => new { x.TenantId, x.EmployeeId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        accrual.HasAlternateKey(x => new { x.TenantId, x.Id });
        accrual.HasIndex(x => new { x.TenantId, x.EmployeeId, x.StartsOn }).IsUnique();
        accrual.Property(x => x.DailyRate).HasPrecision(14, 2);
        accrual.Property(x => x.Bonus).HasPrecision(14, 2);
        accrual.Property(x => x.Deduction).HasPrecision(14, 2);
        accrual.Property(x => x.Stage).IsConcurrencyToken();
        accrual.HasMany(x => x.Adjustments).WithOne().HasForeignKey(x => new { x.TenantId, x.PayrollAccrualId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        var payrollAdjustment = modelBuilder.Entity<PayrollAdjustment>();
        payrollAdjustment.HasIndex(x => new { x.TenantId, x.PayrollAccrualId });
        payrollAdjustment.Property(x => x.Type).HasConversion<int>();
        payrollAdjustment.Property(x => x.Description).HasMaxLength(120);
        payrollAdjustment.Property(x => x.Amount).HasPrecision(14, 2);
        modelBuilder.Entity<Vacancy>().Property(x => x.Title).HasMaxLength(120);
        modelBuilder.Entity<Vacancy>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<EmployeeDraft>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<EmployeeDraft>().Property(x => x.Email).HasMaxLength(200);
        modelBuilder.Entity<EmployeeDraft>().HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
        modelBuilder.Entity<Candidacy>().Property(x => x.Email).HasMaxLength(200);
        modelBuilder.Entity<Candidacy>().HasIndex(x => new { x.TenantId, x.VacancyId, x.Email }).IsUnique();
        modelBuilder.Entity<Candidacy>().HasOne<Vacancy>().WithMany().HasForeignKey(x => new { x.TenantId, x.VacancyId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Candidacy>().HasOne<EmployeeDraft>().WithMany().HasForeignKey(x => new { x.TenantId, x.DraftId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<HiringEvent>().HasOne<Candidacy>().WithMany().HasForeignKey(x => new { x.TenantId, x.CandidacyId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        ApplyTenantQueryFilter<Customer>(modelBuilder);
        ApplyTenantQueryFilter<CustomFieldDefinition>(modelBuilder);
        ApplyTenantQueryFilter<CustomFieldValue>(modelBuilder);
        ApplyTenantQueryFilter<CustomerContact>(modelBuilder);
        ApplyTenantQueryFilter<CustomerTag>(modelBuilder);
        ApplyTenantQueryFilter<CustomerTagAssignment>(modelBuilder);
        ApplyTenantQueryFilter<CustomerSegment>(modelBuilder);
        var delivery = modelBuilder.Entity<DeliveryNote>();
        delivery.HasIndex(x => new { x.TenantId, x.SaleId }).IsUnique();
        delivery.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.SaleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        delivery.Property(x => x.ReceivedAtUtc).IsConcurrencyToken();
        delivery.Property(x => x.Destination).HasMaxLength(300);
        delivery.Property(x => x.Recipient).HasMaxLength(120);
        ApplyTenantQueryFilter<DeliveryNote>(modelBuilder);
        ApplyTenantQueryFilter<Sale>(modelBuilder);
        ApplyTenantQueryFilter<SalesInvoiceDraft>(modelBuilder);
        modelBuilder.Entity<OJunnySyS.Domain.Restaurant.DiningRecipe>().HasIndex(x => new { x.TenantId, x.ActiveDishId }).IsUnique();
        var workshop = modelBuilder.Entity<OJunnySyS.Domain.Workshop.ServiceOrder>();
        workshop.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        workshop.Property(x => x.Labor).HasPrecision(14, 2);
        workshop.Property(x => x.Stage).IsConcurrencyToken();
        ApplyTenantQueryFilter<OJunnySyS.Domain.Workshop.ServiceOrder>(modelBuilder);
        var course = modelBuilder.Entity<OJunnySyS.Domain.Education.TrainingCourse>();
        course.Property(x => x.Title).HasMaxLength(120);
        course.HasIndex(x => new { x.TenantId, x.Title }).IsUnique();
        var cohort = modelBuilder.Entity<OJunnySyS.Domain.Education.TrainingCohort>();
        cohort.Property(x => x.Name).HasMaxLength(80);
        cohort.HasIndex(x => new { x.TenantId, x.CourseId, x.Name, x.Start }).IsUnique();
        cohort.HasOne<OJunnySyS.Domain.Education.TrainingCourse>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        var enrollment = modelBuilder.Entity<OJunnySyS.Domain.Education.TrainingEnrollment>();
        enrollment.HasIndex(x => new { x.TenantId, x.CohortId, x.CustomerId }).IsUnique();
        enrollment.HasOne<OJunnySyS.Domain.Education.TrainingCohort>().WithMany().HasForeignKey(x => x.CohortId).OnDelete(DeleteBehavior.Restrict);
        enrollment.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        ApplyTenantQueryFilter<OJunnySyS.Domain.Education.TrainingCourse>(modelBuilder);
        ApplyTenantQueryFilter<OJunnySyS.Domain.Education.TrainingCohort>(modelBuilder);
        ApplyTenantQueryFilter<OJunnySyS.Domain.Education.TrainingEnrollment>(modelBuilder);
        var listing = modelBuilder.Entity<OJunnySyS.Domain.RealEstate.PropertyListing>();
        listing.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        listing.Property(x => x.Code).HasMaxLength(32);
        listing.Property(x => x.Title).HasMaxLength(160);
        listing.Property(x => x.Location).HasMaxLength(240);
        listing.Property(x => x.AskingPrice).HasPrecision(14, 2);
        listing.Property(x => x.Revision).IsConcurrencyToken();
        ApplyTenantQueryFilter<OJunnySyS.Domain.RealEstate.PropertyListing>(modelBuilder);
        var manufacturing = modelBuilder.Entity<OJunnySyS.Domain.Inventory.ManufacturingOrder>();
        manufacturing.Property(x => x.Quantity).HasPrecision(14, 4);
        manufacturing.Property(x => x.UnitCost).HasPrecision(14, 4);
        manufacturing.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        ApplyTenantQueryFilter<OJunnySyS.Domain.Inventory.ManufacturingOrder>(modelBuilder);
        ApplyTenantQueryFilter<OJunnySyS.Domain.Restaurant.DiningRecipe>(modelBuilder);
        ApplyTenantQueryFilter<OJunnySyS.Domain.Restaurant.DiningOrder>(modelBuilder);
        ApplyTenantQueryFilter<ParkedSale>(modelBuilder);
        ApplyTenantQueryFilter<SalesQuote>(modelBuilder);
        ApplyTenantQueryFilter<SaleReturn>(modelBuilder);
        ApplyTenantQueryFilter<CustomerReceipt>(modelBuilder);
        ApplyTenantQueryFilter<CustomerAdvance>(modelBuilder);
        ApplyTenantQueryFilter<CustomerAdvanceApplication>(modelBuilder);
        ApplyTenantQueryFilter<SalePayment>(modelBuilder);
        ApplyTenantQueryFilter<Supplier>(modelBuilder);
        ApplyTenantQueryFilter<PurchaseOrder>(modelBuilder);
        ApplyTenantQueryFilter<PurchaseRequest>(modelBuilder);
        ApplyTenantQueryFilter<PurchaseRequestLine>(modelBuilder);
        ApplyTenantQueryFilter<SupplierInvoice>(modelBuilder);
        ApplyTenantQueryFilter<SupplierInvoiceLine>(modelBuilder);
        ApplyTenantQueryFilter<SupplierCreditNote>(modelBuilder);
        ApplyTenantQueryFilter<SupplierCreditNoteLine>(modelBuilder);
        ApplyTenantQueryFilter<SupplierCreditApplication>(modelBuilder);
        ApplyTenantQueryFilter<SupplierAdvance>(modelBuilder);
        ApplyTenantQueryFilter<SupplierAdvanceApplication>(modelBuilder);
        ApplyTenantQueryFilter<PurchaseReceiptBatch>(modelBuilder);
        ApplyTenantQueryFilter<InventoryMovement>(modelBuilder);
        ApplyTenantQueryFilter<BankAccount>(modelBuilder);
        ApplyTenantQueryFilter<CostCenter>(modelBuilder);
        ApplyTenantQueryFilter<BudgetAllocation>(modelBuilder);
        ApplyTenantQueryFilter<FixedAsset>(modelBuilder);
        ApplyTenantQueryFilter<FixedAssetApproval>(modelBuilder);
        ApplyTenantQueryFilter<CooperativeMember>(modelBuilder);
        ApplyTenantQueryFilter<CooperativeAccount>(modelBuilder);
        ApplyTenantQueryFilter<CooperativeMovement>(modelBuilder);
        ApplyTenantQueryFilter<CooperativeLoanRequest>(modelBuilder);
        ApplyTenantQueryFilter<CooperativeMemberBankAccount>(modelBuilder);
        ApplyTenantQueryFilter<ChartAccount>(modelBuilder);
        ApplyTenantQueryFilter<AccountingPeriodControl>(modelBuilder);
        ApplyTenantQueryFilter<InventoryAdjustment>(modelBuilder);
        ApplyTenantQueryFilter<InventoryTransfer>(modelBuilder);
        var minimum = modelBuilder.Entity<ReplenishmentMinimum>();
        minimum.HasIndex(x => new { x.TenantId, x.WarehouseId, x.ProductId }).IsUnique();
        minimum.Property(x => x.Minimum).HasPrecision(10, 4).IsConcurrencyToken();
        minimum.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        minimum.HasOne<OJunnySyS.Domain.Catalog.Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        ApplyTenantQueryFilter<ReplenishmentMinimum>(modelBuilder);
        ApplyTenantQueryFilter<WarehouseStock>(modelBuilder);
        ApplyTenantQueryFilter<Warehouse>(modelBuilder);
        ApplyTenantQueryFilter<PosOfflineDevice>(modelBuilder);
        ApplyTenantQueryFilter<PosRegisterPaymentDestination>(modelBuilder);
        ApplyTenantQueryFilter<PosRegisterUser>(modelBuilder);
        ApplyTenantQueryFilter<PosRegister>(modelBuilder);
        ApplyTenantQueryFilter<CashSession>(modelBuilder);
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
        ApplyTenantQueryFilter<TenantPaymentMethod>(modelBuilder);
        ApplyTenantQueryFilter<TenantAuditEvent>(modelBuilder);
        ApplyTenantQueryFilter<AttachmentLegalHoldEvent>(modelBuilder);
        ApplyTenantQueryFilter<ReceivedElectronicFiscalDocument>(modelBuilder);
        ApplyTenantQueryFilter<JournalEntry>(modelBuilder);
        ApplyTenantQueryFilter<JournalEntryLine>(modelBuilder);
        ApplyTenantQueryFilter<BankReconciliation>(modelBuilder);
        ApplyTenantQueryFilter<BankStatementLine>(modelBuilder);
        ApplyTenantQueryFilter<CashMovement>(modelBuilder);
        ApplyTenantQueryFilter<Opportunity>(modelBuilder);
        ApplyTenantQueryFilter<CrmActivity>(modelBuilder);
        ApplyTenantQueryFilter<SupplierPayment>(modelBuilder);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
        modelBuilder.Entity<ApplicationUser>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.SetNull);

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
