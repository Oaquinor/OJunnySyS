using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfAccountingPeriodRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext)
    : IAccountingPeriodRepository
{
    public async Task<IReadOnlyList<AccountingPeriodControl>> GetYearAsync(int year, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var from = new DateOnly(year, 1, 1);
        var through = new DateOnly(year, 12, 1);
        return await db.AccountingPeriodControls.AsNoTracking().Where(x => x.PeriodStart >= from && x.PeriodStart <= through)
            .OrderBy(x => x.PeriodStart).ToArrayAsync(cancellationToken);
    }

    public async Task<AccountingPeriodControl> CloseAsync(DateOnly periodStart, Guid actorId, string reason,
        long? expectedRevision, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = GetActor(actorId);
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await LockTenantAsync(db, tenantId, cancellationToken);
        var period = await db.AccountingPeriodControls.SingleOrDefaultAsync(x => x.PeriodStart == periodStart, cancellationToken);
        if (period is null)
        {
            if (expectedRevision is not null) throw new ConcurrencyConflictException("El período cambió en otra sesión. Recarga antes de cerrar.");
            period = new AccountingPeriodControl(tenantId, periodStart, userId, reason, nowUtc);
            db.AccountingPeriodControls.Add(period);
        }
        else
        {
            if (expectedRevision is null) throw new ConcurrencyConflictException("El período ya tiene historial. Recarga antes de cerrarlo.");
            period.Close(userId, reason, expectedRevision.Value, nowUtc);
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return period;
        }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El período cambió en otra sesión. Recarga antes de cerrar."); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex)) { throw new ConcurrencyConflictException("El período se cerró en otra sesión. Recarga el calendario contable."); }
    }

    public async Task<AccountingPeriodControl> ReopenAsync(DateOnly periodStart, Guid actorId, string reason,
        long expectedRevision, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = GetActor(actorId);
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await LockTenantAsync(db, tenantId, cancellationToken);
        var period = await db.AccountingPeriodControls.SingleOrDefaultAsync(x => x.PeriodStart == periodStart, cancellationToken)
            ?? throw new DomainException("El período no tiene un cierre registrado.");
        period.Reopen(userId, reason, expectedRevision, nowUtc);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return period;
        }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El período cambió en otra sesión. Recarga antes de reabrir."); }
    }

    private (Guid TenantId, Guid UserId) GetActor(Guid actorId)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var userId = tenantContext.CurrentUserId ?? throw new TenantAccessException("Inicia sesión para gestionar períodos contables.");
        if (actorId == Guid.Empty || actorId != userId) throw new TenantAccessException("El usuario activo no coincide con el responsable de la operación.");
        return (tenantId, userId);
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken ct)
    {
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantContext.GetRequiredTenantId();
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private static async Task LockTenantAsync(StoreDbContext db, Guid tenantId, CancellationToken ct) =>
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE")
            .AsNoTracking().SingleOrDefaultAsync(ct)
            ?? throw new DomainException("La empresa activa no existe.");

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
        || exception.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true;
}
