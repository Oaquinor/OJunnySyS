using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfBudgetRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext) : IBudgetRepository
{
    public async Task<BudgetReportDto> GetReportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var through = to.AddMonths(1).AddDays(-1);
        var allocations = await db.BudgetAllocations.AsNoTracking()
            .Where(x => x.PeriodStart >= from && x.PeriodStart <= to)
            .OrderBy(x => x.PeriodStart).ThenBy(x => x.AccountCode).ThenBy(x => x.CostCenterCode)
            .ToArrayAsync(cancellationToken);
        var execution = await (from line in db.JournalEntryLines.AsNoTracking()
                               join entry in db.JournalEntries.AsNoTracking()
                                   on new { line.TenantId, line.JournalEntryId } equals new { entry.TenantId, JournalEntryId = entry.Id }
                               join account in db.ChartAccounts.AsNoTracking()
                                   on new { line.TenantId, line.AccountId } equals new { account.TenantId, AccountId = account.Id }
                               where entry.Status == JournalEntryStatus.Posted && entry.EntryDate >= @from && entry.EntryDate <= through && account.Type == AccountType.Expense
                               group line by new { line.AccountId, line.CostCenterId, entry.EntryDate.Year, entry.EntryDate.Month } into bucket
                               select new
                               {
                                   bucket.Key.AccountId,
                                   bucket.Key.CostCenterId,
                                   Year = bucket.Key.Year,
                                   Month = bucket.Key.Month,
                                   Amount = bucket.Sum(x => x.Debit - x.Credit)
                               }).ToArrayAsync(cancellationToken);

        var rows = allocations.Select(allocation =>
        {
            var actual = execution.Where(x => x.AccountId == allocation.AccountId && x.CostCenterId == allocation.CostCenterId
                && x.Year == allocation.PeriodStart.Year && x.Month == allocation.PeriodStart.Month).Sum(x => x.Amount);
            return ToDto(allocation, actual);
        }).ToArray();
        return new BudgetReportDto(from, to, rows, rows.Sum(x => x.PlannedAmount), rows.Sum(x => x.ExecutedAmount), rows.Sum(x => x.AvailableAmount));
    }

    public async Task<BudgetAllocationDto> SaveAllocationAsync(SaveBudgetAllocationRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        var account = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId && x.IsActive && x.Type == AccountType.Expense, cancellationToken)
            ?? throw new DomainException("Selecciona una cuenta de gasto activa de la empresa.");
        CostCenter? center = null;
        if (request.CostCenterId is { } centerId)
            center = await db.CostCenters.SingleOrDefaultAsync(x => x.Id == centerId && x.IsActive, cancellationToken)
                ?? throw new DomainException("Selecciona un centro de costo activo de la empresa.");

        var allocation = await db.BudgetAllocations.SingleOrDefaultAsync(x => x.PeriodStart == request.PeriodStart
            && x.AccountId == request.AccountId && x.CostCenterId == request.CostCenterId, cancellationToken);
        if (allocation is null)
        {
            if (request.ExpectedRevision is not null) throw new ConcurrencyConflictException("La asignación del presupuesto ya no existe. Recarga antes de guardar.");
            allocation = new BudgetAllocation(tenantId, request.PeriodStart, account.Id, account.Code, account.Name,
                request.PlannedAmount, center?.Id, center?.Code, center?.Name);
            db.BudgetAllocations.Add(allocation);
        }
        else
        {
            if (request.ExpectedRevision is null) throw new ConcurrencyConflictException("La asignación del presupuesto ya existe. Recarga antes de editarla.");
            allocation.Revise(request.PlannedAmount, request.ExpectedRevision.Value);
        }

        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El presupuesto cambió en otra sesión. Recarga antes de guardar."); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex)) { throw new ConcurrencyConflictException("Otra sesión creó esta asignación. Recarga el presupuesto."); }
        var actual = await GetActualAsync(db, allocation, cancellationToken);
        return ToDto(allocation, actual);
    }

    public async Task DeleteAllocationAsync(Guid allocationId, DeleteBudgetAllocationRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var allocation = await db.BudgetAllocations.SingleOrDefaultAsync(x => x.Id == allocationId, cancellationToken)
            ?? throw new DomainException("La asignación del presupuesto no existe en la empresa activa.");
        if (allocation.Revision != request.ExpectedRevision) throw new ConcurrencyConflictException("El presupuesto cambió en otra sesión. Recarga antes de quitarlo.");
        db.BudgetAllocations.Remove(allocation);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El presupuesto cambió en otra sesión. Recarga antes de quitarlo."); }
    }

    private async Task<decimal> GetActualAsync(StoreDbContext db, BudgetAllocation allocation, CancellationToken ct) =>
        await (from line in db.JournalEntryLines.AsNoTracking()
               join entry in db.JournalEntries.AsNoTracking()
                   on new { line.TenantId, line.JournalEntryId } equals new { entry.TenantId, JournalEntryId = entry.Id }
               where line.AccountId == allocation.AccountId && line.CostCenterId == allocation.CostCenterId
                   && entry.Status == JournalEntryStatus.Posted && entry.EntryDate >= allocation.PeriodStart
                   && entry.EntryDate < allocation.PeriodStart.AddMonths(1)
               select line.Debit - line.Credit).SumAsync(ct);

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken ct)
    {
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantContext.GetRequiredTenantId();
        return db;
    }

    private static BudgetAllocationDto ToDto(BudgetAllocation allocation, decimal executed)
    {
        var available = allocation.PlannedAmount - executed;
        return new BudgetAllocationDto(allocation.Id, allocation.PeriodStart, allocation.AccountId, allocation.AccountCode,
            allocation.AccountName, allocation.CostCenterId, allocation.CostCenterCode,
            allocation.CostCenterName ?? "Sin centro de costo", allocation.PlannedAmount, executed, available,
            allocation.PlannedAmount == 0 ? 0 : decimal.Round(executed / allocation.PlannedAmount * 100m, 1), allocation.Revision);
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
        || exception.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true;
}
