using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Reporting;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfDashboardWidgetPreferenceRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IDashboardWidgetPreferenceRepository
{
    public async Task<IReadOnlyList<DashboardWidgetPreference>> GetAsync(CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, userId, cancellationToken);
        return await db.DashboardWidgetPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .OrderBy(x => x.SortOrder).ToArrayAsync(cancellationToken);
    }

    public async Task SaveAsync(IReadOnlyCollection<DashboardWidgetPreferenceSetting> settings,
        CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, userId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.DashboardWidgetPreferences.Where(x => x.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        db.DashboardWidgetPreferences.AddRange(settings.Select(x => new DashboardWidgetPreference(
            tenantId, userId, x.WidgetKey, x.SortOrder, x.IsVisible)));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, userId, cancellationToken);
        await db.DashboardWidgetPreferences.Where(x => x.UserId == userId).ExecuteDeleteAsync(cancellationToken);
    }

    private async Task<(Guid TenantId, Guid UserId)> EnsureAccessAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var userId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para personalizar el tablero.");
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
