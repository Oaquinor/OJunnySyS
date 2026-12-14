using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Persistence;

internal static class AccountingCutoffQueries
{
    // Posted documents use the ledger's effective date. Legacy rows without a posting
    // retain their recorded instant; a later posting must never fall back to that instant.
    public static IQueryable<T> ThroughAccountingCutoff<T>(this IQueryable<T> query, StoreDbContext db,
        string sourceType, DateOnly date, DateTimeOffset endUtc) where T : TenantEntity =>
        query.Where(entity => db.JournalEntries.AsNoTracking().Any(entry => entry.SourceType == sourceType &&
                entry.SourceId == entity.Id && entry.Status == JournalEntryStatus.Posted && entry.EntryDate <= date) ||
            (!db.JournalEntries.AsNoTracking().Any(entry => entry.SourceType == sourceType && entry.SourceId == entity.Id)
                && entity.CreatedAtUtc < endUtc));
}
