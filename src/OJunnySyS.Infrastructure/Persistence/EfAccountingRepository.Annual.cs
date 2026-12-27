using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfAccountingRepository : IAnnualClosingReader
{
    public async Task<AnnualLedger> ReadYearAsync(int year)
    {
        await using var db = await CreateDbContextAsync(default);
        var tenantId = tenantContext.GetRequiredTenantId();
        var now = DateTimeOffset.UtcNow;
        if (tenantContext.CurrentUserId is not Guid actor || !await TenantPermissionQueries
                .UsersWithPermission(db, tenantId, TenantPermissions.AccountingManage, now).AnyAsync(x => x.Id == actor))
            throw new DomainException("No tienes permiso para consultar el cierre contable.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        var company = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenantId);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, company.TimeZoneId).DateTime);
        if (year < 2000 || year > today.Year) throw new DomainException("Revisa el año del ejercicio.");
        var start = new DateOnly(year, 1, 1);
        var end = new DateOnly(year, 12, 31);
        var months = await db.AccountingPeriodControls.AsNoTracking()
            .Where(x => x.PeriodStart >= start && x.PeriodStart <= end && x.IsClosed)
            .Select(x => x.PeriodStart).ToArrayAsync();
        var entries = db.JournalEntries.AsNoTracking().Where(e => e.Status == JournalEntryStatus.Posted &&
            e.EntryDate >= start && e.EntryDate <= end);
        var debit = await entries.SumAsync(e => (decimal?)e.TotalDebit) ?? 0;
        var credit = await entries.SumAsync(e => (decimal?)e.TotalCredit) ?? 0;
        var balances = await db.JournalEntryLines.AsNoTracking()
            .Join(entries, l => new { l.TenantId, l.JournalEntryId }, e => new { e.TenantId, JournalEntryId = e.Id }, (l,e) => l)
            .GroupBy(l => l.AccountId)
            .Select(g => new { Id = g.Key, Debit = g.Sum(x => x.Debit), Credit = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.Id);
        var accounts = await db.ChartAccounts.AsNoTracking().OrderBy(x => x.Code).ToArrayAsync();
        return new(year, company.CurrencyCode, today, months.Select(x => x.Month).ToArray(),
            accounts.Select(x => new ClosingBalance(x.Id, x.Code, x.Name, x.Type, x.IsActive,
                balances.GetValueOrDefault(x.Id)?.Debit ?? 0, balances.GetValueOrDefault(x.Id)?.Credit ?? 0)).ToArray(),
            debit, credit, company.Name);
    }
}
