using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfInventoryOperationsRepository : IManufacturingService
{
    private async Task<Guid> ManufacturingActorAsync(StoreDbContext db)
    {
        var actor = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión.");
        if (!await TenantPermissionQueries.UsersWithPermission(db, tenantContext.GetRequiredTenantId(),
                TenantPermissions.InventoryManage, businessClock.UtcNow).AnyAsync(x => x.Id == actor))
            throw new DomainException("No tienes permiso para administrar inventario.");
        return actor;
    }

    public async Task<ManufacturingBoard> GetManufacturingAsync()
    {
        await using var db = await CreateDbContextAsync(default);
        await ManufacturingActorAsync(db);
        return new(
            await db.Products.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Sku)
                .Select(x => new ManufacturingOption(x.Id, x.Sku + " · " + x.Name)).ToListAsync(),
            await db.Warehouses.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
                .Select(x => new ManufacturingOption(x.Id, x.Code + " · " + x.Name)).ToListAsync(),
            await db.ManufacturingOrders.AsNoTracking().OrderBy(x => x.ExecutedAtUtc != null)
                .ThenByDescending(x => x.CreatedAtUtc).ToListAsync());
    }

    public async Task<ManufacturingReconciliation> ReconcileAsync(Guid orderId)
    {
        await using var db = await CreateDbContextAsync(default);
        await ManufacturingActorAsync(db);
        var tenant = tenantContext.GetRequiredTenantId();
        var order = await db.ManufacturingOrders.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == orderId)
            ?? throw new DomainException("Orden no disponible.");
        var reference = order.Reference;
        var movements = await db.InventoryMovements.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.Reference == reference)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync();
        return ManufacturingReconciliation.Compare(order, movements);
    }

    public async Task DraftAsync(Guid key, Guid warehouse, Guid output, decimal quantity, IReadOnlyList<MaterialRequirement> materials)
    {
        await using var db = await CreateDbContextAsync(default);
        var actor = await ManufacturingActorAsync(db);
        var tenant = tenantContext.GetRequiredTenantId();
        var order = new ManufacturingOrder(tenant, key, actor, warehouse, output, quantity, materials);
        var ids = materials.Select(m => m.ProductId).Append(output).ToArray();
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouse && x.IsActive) ||
            await db.Products.CountAsync(x => x.IsActive && ids.Contains(x.Id)) != ids.Length)
            throw new DomainException("Selecciona productos y almacén activos de la empresa.");
        if (await db.ManufacturingOrders.AnyAsync(x => x.Id == key))
            throw new DomainException("La orden ya se guardó. Actualiza el listado.");
        db.ManufacturingOrders.Add(order);
        await db.SaveChangesAsync();
    }

    public async Task<bool> ManufactureAsync(Guid orderId)
    {
        await using var db = await CreateDbContextAsync(default);
        var actor = await ManufacturingActorAsync(db);
        var tenant = tenantContext.GetRequiredTenantId();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var order = await db.ManufacturingOrders.FromSqlInterpolated(
            $"SELECT * FROM ManufacturingOrders WHERE TenantId={tenant} AND Id={orderId} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Orden no disponible.");
        if (order.ExecutedAtUtc.HasValue) return false;
        await db.QueryTenantLock(tenant).SingleAsync();
        var now = businessClock.UtcNow;
        var month = DateOnly.FromDateTime(businessClock.ToBusinessTime(now).DateTime);
        month = month.AddDays(1 - month.Day);
        if (await db.QueryClosedAccountingPeriods(month, month).AnyAsync())
            throw new DomainException("El período está cerrado.");
        var warehouse = order.WarehouseId;
        if (await db.Warehouses.FromSqlInterpolated(
            $"SELECT * FROM Warehouses WHERE TenantId={tenant} AND Id={warehouse} AND IsActive=1 FOR UPDATE")
            .SingleOrDefaultAsync() == null)
            throw new DomainException("El almacén ya no está activo.");

        var usage = new List<MaterialUsage>();
        var requirements = order.Materials();
        // All orders lock product and warehouse balances in the same order.
        foreach (var id in requirements.Select(x => x.ProductId).Append(order.ProductId).OrderBy(x => x))
        {
            var product = await db.Products.FromSqlInterpolated(
                $"SELECT * FROM Products WHERE TenantId={tenant} AND Id={id} AND IsActive=1 FOR UPDATE")
                .SingleOrDefaultAsync() ?? throw new DomainException("Un producto no está activo.");
            var stock = await db.WarehouseStocks.FromSqlInterpolated(
                $"SELECT * FROM WarehouseStocks WHERE TenantId={tenant} AND WarehouseId={warehouse} AND ProductId={id} FOR UPDATE")
                .SingleOrDefaultAsync();
            if (id == order.ProductId)
            {
                if (stock == null) db.WarehouseStocks.Add(new WarehouseStock(tenant, warehouse, id, 0));
                continue;
            }
            var units = requirements.Single(m => m.ProductId == id).Quantity;
            if (stock == null || stock.Quantity < units)
                throw new DomainException($"Existencias insuficientes de {product.Sku} en este almacén.");
            stock.Adjust(-units);
            var cost = product.ConsumeInventory(units);
            if (cost.UncostedQuantity != 0 || cost.UnitCost <= 0)
                throw new DomainException($"Completa la valoración de {product.Sku}.");
            usage.Add(new(id, units, cost.UnitCost));
            db.InventoryMovements.Add(new InventoryMovement(tenant, id, InventoryMovementType.ManufacturingIssue,
                -units, stock.Quantity, order.Reference, warehouse));
        }

        order.Complete(usage, actor, now);
        var finished = db.Products.Local.Single(p => p.Id == order.ProductId);
        var destination = db.WarehouseStocks.Local.Single(s => s.ProductId == order.ProductId && s.WarehouseId == warehouse);
        finished.ApplyInventoryAdjustment(order.Quantity, order.UnitCost);
        destination.Adjust(order.Quantity);
        db.InventoryMovements.Add(new InventoryMovement(tenant, order.ProductId, InventoryMovementType.ManufacturingReceipt,
            order.Quantity, destination.Quantity, order.Reference, warehouse));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }
}
