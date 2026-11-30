using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfReportFavoriteRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IReportFavoriteRepository
{
    public async Task<IReadOnlyList<ReportFavorite>> GetAsync(CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, userId, cancellationToken);
        return await db.ReportFavorites.AsNoTracking().Where(x => x.UserId == userId)
            .OrderBy(x => x.ReportKey).ToListAsync(cancellationToken);
    }

    public async Task SetAsync(string reportKey, bool isFavorite, CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, userId, cancellationToken);
        var existing = await db.ReportFavorites.SingleOrDefaultAsync(x => x.UserId == userId && x.ReportKey == reportKey, cancellationToken);
        if (isFavorite && existing is null)
            db.ReportFavorites.Add(new ReportFavorite(tenantId, userId, reportKey));
        else if (!isFavorite && existing is not null)
            db.ReportFavorites.Remove(existing);
        else
            return;

        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) when (isFavorite)
        {
            // A repeated request racing on the unique key is equivalent to the requested state.
            await using var verify = await CreateDbContextAsync(tenantId, userId, cancellationToken);
            if (!await verify.ReportFavorites.AnyAsync(x => x.UserId == userId && x.ReportKey == reportKey, cancellationToken)) throw;
        }
    }

    private async Task<(Guid TenantId, Guid UserId)> EnsureAccessAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var userId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para guardar tus informes favoritos.");
        await tenantAccess.EnsureCanOperateAsync(tenantId, userId, ct);
        return (tenantId, userId);
    }

    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = userId;
        return db;
    }
}
