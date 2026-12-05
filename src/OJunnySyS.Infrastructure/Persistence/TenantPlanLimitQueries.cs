using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

internal static class TenantPlanLimitQueries
{
    public static async Task<TenantPlan?> GetPlanAsync(StoreDbContext db, Guid tenantId, CancellationToken cancellationToken)
    {
        var planCode = await db.Tenants.AsNoTracking().Where(x => x.Id == tenantId)
            .Select(x => x.PlanCode).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        return await db.TenantPlans.AsNoTracking().SingleOrDefaultAsync(x => x.Code == planCode, cancellationToken);
    }

    public static async Task EnsureUserCapacityAsync(StoreDbContext db, Guid tenantId, CancellationToken cancellationToken)
    {
        var plan = await GetPlanAsync(db, tenantId, cancellationToken);
        if (plan?.MaxUsers is not { } limit) return;
        var now = DateTimeOffset.UtcNow;
        var count = await db.Users.CountAsync(x => x.TenantId == tenantId && (x.LockoutEnd == null || x.LockoutEnd <= now), cancellationToken);
        if (count >= limit)
            throw new DomainException($"El plan permite {limit} cuentas activas y la empresa ya alcanzó ese límite. Desactiva una cuenta o cambia de plan.");
    }

    public static async Task EnsureProductCapacityAsync(StoreDbContext db, Guid tenantId, int requested, CancellationToken cancellationToken)
    {
        if (requested <= 0) return;
        var plan = await GetPlanAsync(db, tenantId, cancellationToken);
        if (plan?.MaxProducts is not { } limit) return;
        var count = await db.Products.CountAsync(x => x.TenantId == tenantId, cancellationToken);
        if ((long)count + requested > limit)
            throw new DomainException($"El plan permite {limit} productos y esta operación superaría el límite. Desactiva productos o cambia de plan.");
    }
}
