using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfDeliveryService(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, IBusinessClock clock) : IDeliveryService
{
    private Guid Tenant => scope.GetRequiredTenantId();
    private Guid Actor => scope.CurrentUserId ?? throw new DomainException("Inicia sesión.");

    private async Task<bool> Access(StoreDbContext db)
    {
        db.CurrentTenantId = Tenant;
        db.CurrentUserId = Actor;
        await guard.EnsureCanOperateAsync(Tenant, Actor, default);
        Task<bool> Has(string code) => TenantPermissionQueries.UsersWithPermission(db, Tenant, code, clock.UtcNow)
            .AnyAsync(x => x.Id == Actor);
        if (!await Has(TenantPermissions.SalesRead)) throw new DomainException("Sin acceso a ventas.");
        return await Has(TenantPermissions.SalesInvoicesManage);
    }

    private static async Task<string?> Blocked(StoreDbContext db, Sale sale)
    {
        if (sale.Status != SaleStatus.Completed) return "Venta anulada. Despacho bloqueado.";
        if (await db.SaleReturns.AnyAsync(x => x.SaleId == sale.Id))
            return "Esta venta tiene devoluciones. Revisa las cantidades antes de gestionar la entrega.";
        return null;
    }

    public async Task<DeliveryView> LoadAsync(Guid saleId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var manage = await Access(db);
        var sale = await db.Sales.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == saleId && x.TenantId == Tenant)
            ?? throw new DomainException("Venta no disponible.");
        var note = await db.DeliveryNotes.AsNoTracking().SingleOrDefaultAsync(x => x.SaleId == saleId);
        var company = await db.Tenants.Where(x => x.Id == Tenant).Select(x => x.Name).SingleAsync();
        return new(company, sale.Number, note?.Customer ?? sale.CustomerName,
            note?.Items() ?? sale.Lines.Select(x => new DeliveryItem(x.Sku, x.ProductName, x.Quantity)).ToArray(),
            note, manage, await Blocked(db, sale));
    }

    public Task IssueAsync(Guid saleId, string destination) => Save(saleId, destination, false);
    public Task ReceiveAsync(Guid saleId, string recipient) => Save(saleId, recipient, true);

    private async Task Save(Guid id, string value, bool receive)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!await Access(db)) throw new DomainException("Necesitas permiso para gestionar facturas.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var sale = await db.Sales.FromSqlInterpolated(
            $"SELECT * FROM Sales WHERE TenantId={Tenant} AND Id={id} FOR UPDATE")
            .SingleOrDefaultAsync() ?? throw new DomainException("Venta no disponible.");
        if (await Blocked(db, sale) is { } reason) throw new DomainException(reason);
        var note = await db.DeliveryNotes.SingleOrDefaultAsync(x => x.SaleId == id);
        if (receive)
        {
            if (note == null) throw new DomainException("Emite el conduce antes de confirmar la recepción.");
            note.Receive(value, Actor, clock.UtcNow);
        }
        else
        {
            if (note != null) throw new DomainException("La venta ya tiene un conduce. Consulta el documento existente.");
            await db.Entry(sale).Collection(x => x.Lines).LoadAsync();
            db.DeliveryNotes.Add(new DeliveryNote(sale, value, Actor, clock.UtcNow));
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
