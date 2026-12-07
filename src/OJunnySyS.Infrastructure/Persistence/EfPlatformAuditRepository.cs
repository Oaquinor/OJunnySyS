using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Audit;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPlatformAuditRepository(IDbContextFactory<StoreDbContext> contextFactory) : IPlatformAuditRepository
{
    public async Task RecordAsync(PlatformAuditEvent auditEvent, CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.PlatformAuditEvents.Add(auditEvent);
        await db.SaveChangesAsync(cancellationToken);
    }
}
