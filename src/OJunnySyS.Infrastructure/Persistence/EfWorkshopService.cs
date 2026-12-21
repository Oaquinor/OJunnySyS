using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Workshop;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfWorkshopService(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, IBusinessClock clock) : IWorkshopService
{
    private Guid Tenant => scope.GetRequiredTenantId();
    private Guid Actor => scope.CurrentUserId ?? throw new DomainException("Inicia sesión para operar en Taller.");
    private Task<bool> Allowed(StoreDbContext db, string permission) =>
        TenantPermissionQueries.UsersWithPermission(db, Tenant, permission, clock.UtcNow).AnyAsync(x => x.Id == Actor);

    private async Task Check(StoreDbContext db)
    {
        db.CurrentTenantId = Tenant;
        db.CurrentUserId = Actor;
        await guard.EnsureCanOperateAsync(Tenant, Actor, default);
        if (!await Allowed(db, TenantPermissions.WorkshopManage))
            throw new DomainException("No tienes acceso a Taller.");
    }

    public async Task<WorkshopBoard> LoadAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        var customers = await db.Customers.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.FirstName)
            .Select(x => new WorkshopItem(x.Id, x.FullName, 0)).ToListAsync();
        var products = await db.Products.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Sku)
            .Select(x => new WorkshopItem(x.Id, x.Sku + " · " + x.Name, x.UnitPrice)).ToListAsync();
        var orders = await db.ServiceOrders.AsNoTracking().OrderBy(x => x.Stage == ServiceStage.Delivered)
            .ThenByDescending(x => x.CreatedAtUtc).ToListAsync();
        return new(customers, products, orders, await Allowed(db, TenantPermissions.WorkshopApprove),
            await db.Tenants.Where(x => x.Id == Tenant).Select(x => x.CurrencyCode).SingleAsync());
    }

    public async Task ReceiveAsync(Guid key, Guid customer, string equipment, string issue)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        await using var tx = await db.Database.BeginTransactionAsync();
        var client = await db.Customers.FromSqlInterpolated(
            $"SELECT * FROM Customers WHERE TenantId={Tenant} AND Id={customer} AND IsActive=1 FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Selecciona un cliente activo de tu empresa.");
        var order = new ServiceOrder(Tenant, key, customer, client.FullName, equipment, issue, Actor);
        var prior = await db.ServiceOrders.FromSqlInterpolated(
            $"SELECT * FROM ServiceOrders WHERE TenantId={Tenant} AND Id={key} FOR UPDATE").SingleOrDefaultAsync();
        if (prior != null)
        {
            if (prior.ReceivedBy != Actor || prior.CustomerId != customer || prior.Equipment != order.Equipment || prior.Issue != order.Issue)
                throw new DomainException("Ya existe otra recepción con esta referencia.");
            return;
        }
        db.ServiceOrders.Add(order);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task Change(Guid id, Func<StoreDbContext, ServiceOrder, Task> apply)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = await db.ServiceOrders.FromSqlInterpolated(
            $"SELECT * FROM ServiceOrders WHERE TenantId={Tenant} AND Id={id} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Orden no disponible.");
        await apply(db, order);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public Task DiagnoseAsync(Guid id, string diagnosis) => Change(id, (_, order) =>
    {
        order.Diagnose(diagnosis);
        return Task.CompletedTask;
    });

    public Task EstimateAsync(Guid id, string work, decimal labor, IReadOnlyList<ServicePart> parts) =>
        Change(id, async (db, order) =>
        {
            var ids = parts.Select(p => p.ProductId).ToArray();
            var catalog = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id) && x.IsActive)
                .ToDictionaryAsync(x => x.Id);
            var lines = new List<ServicePart>();
            foreach (var part in parts)
            {
                if (!catalog.TryGetValue(part.ProductId, out var item) || part.Price != item.UnitPrice)
                    throw new DomainException("El repuesto o su precio cambió. Actualiza antes de presupuestar.");
                lines.Add(new(item.Id, item.Sku + " · " + item.Name, part.Units, item.UnitPrice));
            }
            order.Estimate(work, labor, lines);
        });

    public Task AuthorizeAsync(Guid id, string note) => Change(id, async (db, order) =>
    {
        if (!await Allowed(db, TenantPermissions.WorkshopApprove))
            throw new DomainException("No tienes permiso para autorizar presupuestos.");
        order.Authorize(Actor, note, clock.UtcNow);
    });

    public Task ReviewPartsAsync(Guid id, IReadOnlyDictionary<Guid, decimal> used, string reason) =>
        Change(id, async (db, order) =>
        {
            if (!await Allowed(db, TenantPermissions.WorkshopApprove))
                throw new DomainException("Necesitas autorización de taller para confirmar el uso de repuestos.");
            order.ReviewParts(Actor, clock.UtcNow, reason, used);
        });

    public Task DeliverAsync(Guid id, string note) => Change(id, (_, order) =>
    {
        order.Deliver(Actor, note, clock.UtcNow);
        return Task.CompletedTask;
    });
}
