using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfReplenishmentSettings(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, IBusinessClock clock) : IReplenishmentSettings
{
    private async Task<ReplenishmentMinimum?> FindAsync(StoreDbContext db, Guid warehouse, Guid product)
    {
        var tenant = scope.GetRequiredTenantId();
        var actor = scope.CurrentUserId ?? throw new DomainException("Inicia sesión.");
        db.CurrentTenantId = tenant;
        db.CurrentUserId = actor;
        await guard.EnsureCanOperateAsync(tenant, actor, default);
        if (!await TenantPermissionQueries.UsersWithPermission(db, tenant, TenantPermissions.PurchasesManage,
                clock.UtcNow).AnyAsync(x => x.Id == actor))
            throw new DomainException("Necesitas permiso para gestionar compras.");
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouse && x.IsActive) ||
            !await db.Products.AnyAsync(x => x.Id == product && x.IsActive))
            throw new DomainException("Selecciona un almacén y un producto activos de esta empresa.");
        return await db.ReplenishmentMinimums.SingleOrDefaultAsync(x => x.WarehouseId == warehouse && x.ProductId == product);
    }

    public async Task<decimal?> GetAsync(Guid warehouse, Guid product)
    {
        await using var db = await factory.CreateDbContextAsync();
        return (await FindAsync(db, warehouse, product))?.Minimum;
    }

    public async Task SaveAsync(Guid warehouse, Guid product, decimal? expected, decimal? minimum)
    {
        await using var db = await factory.CreateDbContextAsync();
        var current = await FindAsync(db, warehouse, product);
        if (current?.Minimum != expected) throw new DomainException("El mínimo cambió. Actualiza antes de guardar.");
        if (minimum is decimal amount)
        {
            if (current is null)
                db.ReplenishmentMinimums.Add(new ReplenishmentMinimum(scope.GetRequiredTenantId(), warehouse, product, amount));
            else current.SetMinimum(amount);
        }
        else if (current is not null) db.ReplenishmentMinimums.Remove(current);
        await db.SaveChangesAsync();
    }
}
