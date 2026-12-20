using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Restaurant;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfSalesRepository : IDiningService
{
    private const string DiningRegister = "MAIN";
    private Guid DiningActor => tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión.");

    private async Task<PosRegister> RequireDiningAsync(StoreDbContext db)
    {
        var tenant = tenantContext.GetRequiredTenantId();
        await PosActorAuthorization.RequireCanUseAsync(db, tenantContext, tenant, DiningActor,
            businessClock.UtcNow, default, TenantPermissions.PosUse);
        var register = await db.PosRegisters.AsNoTracking().SingleOrDefaultAsync(r => r.Code == DiningRegister && r.IsActive)
            ?? throw new DomainException("Activa la terminal MAIN para usar las mesas.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenant, register.Id, DiningActor, default);
        return register;
    }

    private static DiningTicket Ticket(DiningOrder order) =>
        new(order, JsonSerializer.Deserialize<DiningLine[]>(order.LinesJson)
            ?? throw new DomainException("No se pudo leer la comanda."));

    public async Task<DiningBoard> GetDiningBoardAsync(string search)
    {
        await using var db = await CreateDbContextAsync(default);
        var register = await RequireDiningAsync(db);
        var term = search.Trim();
        var products = await (from p in db.Products.AsNoTracking()
            join stock in db.WarehouseStocks on p.Id equals stock.ProductId
            where p.IsActive && stock.WarehouseId == register.WarehouseId && stock.Quantity > 0 &&
                (term == "" || p.Name.Contains(term) || p.Sku.Contains(term))
            orderby p.Name, p.Id
            select new DiningProduct(p.Id, p.DisplayName, p.Sku, stock.Quantity)).Take(50).ToListAsync();
        var orders = await db.DiningOrders.AsNoTracking().Where(x => x.OccupiedTable != null)
            .OrderBy(x => x.TableNumber).ToListAsync();
        var open = await db.CashSessions.AnyAsync(x => x.RegisterCode == DiningRegister && x.Status == CashSessionStatus.Open);
        var tenders = await db.TenantPaymentMethods.AsNoTracking()
            .Where(m => m.IsActive && m.Type != PaymentMethodType.Cash)
            .OrderBy(m => m.Name).Select(m => new DiningTender(m.Id, m.Name)).ToListAsync();
        return new(tenders, products, orders.Select(Ticket).ToArray(), open);
    }

    public async Task SendOrderAsync(int table, IReadOnlyList<DiningItem> items)
    {
        if (items.Count is < 1 or > 100 || items.Select(x => x.ProductId).Distinct().Count() != items.Count)
            throw new DomainException("Usa entre 1 y 100 artículos distintos.");
        await using var db = await CreateDbContextAsync(default);
        var register = await RequireDiningAsync(db);
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId);
        var profiles = await db.TaxProfiles.AsNoTracking().ToDictionaryAsync(x => x.Id);
        var ids = items.Select(x => x.ProductId).ToArray();
        var catalog = await db.Products.AsNoTracking().Where(x => x.IsActive && ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var stock = await db.WarehouseStocks.AsNoTracking().Where(x => x.WarehouseId == register.WarehouseId &&
            ids.Contains(x.ProductId)).ToDictionaryAsync(x => x.ProductId);
        var lines = new List<DiningLine>();
        var stations = PrepStation.None;
        foreach (var item in items)
        {
            if (item.Station is not (PrepStation.Kitchen or PrepStation.Bar) ||
                !catalog.TryGetValue(item.ProductId, out var product) ||
                !stock.TryGetValue(item.ProductId, out var balance) || balance.Quantity < item.Quantity)
                throw new DomainException("Revisa los artículos, su estación y las existencias disponibles.");
            var price = await ResolveLinePricingAsync(db, product, null, register.DefaultPriceListId,
                tenant.DefaultTaxRate, profiles, default);
            var line = new SaleLine(product.Id, product.Sku, product.DisplayName, price.UnitPrice, item.Quantity,
                price.TaxRate, dgiiTaxIndicator: price.DgiiTaxIndicator);
            lines.Add(new(item, product.DisplayName, price.UnitPrice, price.TaxRate, line.TaxAmount, line.LineTotal + line.TaxAmount));
            stations |= item.Station;
        }
        db.DiningOrders.Add(new DiningOrder(tenantId, table, DiningActor, JsonSerializer.Serialize(lines), stations, lines.Sum(l => l.Total)));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 })
        {
            throw new DomainException("Esta mesa ya tiene una cuenta abierta. Actualiza las mesas.");
        }
    }

    private static async Task<DiningOrder> LockDiningAsync(StoreDbContext db, Guid id, CancellationToken ct) =>
        await db.DiningOrders.FromSqlInterpolated($"SELECT * FROM DiningOrders WHERE TenantId = {db.CurrentTenantId} AND Id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw new DomainException("La comanda no está disponible.");

    public Task PrepareAsync(Guid id, PrepStation station) => ChangeOrderAsync(id, o => o.MarkReady(station));

    public Task CancelOrderAsync(Guid id, string reason) => ChangeOrderAsync(id, o => o.Cancel(DiningActor, reason));

    private async Task ChangeOrderAsync(Guid id, Action<DiningOrder> update)
    {
        await using var db = await CreateDbContextAsync(default);
        await RequireDiningAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync();
        update(await LockDiningAsync(db, id, default));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<Guid> PayOrderAsync(Guid id, decimal cashReceived, Guid? secondMethod = null, decimal secondAmount = 0, string? reference = null)
    {
        await using var db = await CreateDbContextAsync(default);
        var register = await RequireDiningAsync(db);
        var order = await db.DiningOrders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new DomainException("La mesa no existe.");
        if (order.SaleId.HasValue) return order.SaleId.Value;
        if (secondMethod.HasValue != (secondAmount > 0) || secondAmount < 0 || secondAmount >= order.Total ||
            decimal.Round(secondAmount, 2) != secondAmount || decimal.Round(cashReceived, 2) != cashReceived)
            throw new DomainException("Usa dos importes positivos, con un máximo de dos decimales.");
        var cashAmount = order.Total - secondAmount;
        if (secondMethod.HasValue && !await db.TenantPaymentMethods.AsNoTracking().AnyAsync(m =>
                m.Id == secondMethod && m.IsActive && m.Type != PaymentMethodType.Cash))
            throw new DomainException("Selecciona un segundo medio activo distinto de efectivo.");
        if (order.OccupiedTable == null || order.Ready != order.Stations || cashReceived < cashAmount)
            throw new DomainException("Confirma la preparación y el efectivo recibido.");
        var cash = await db.TenantPaymentMethods.AsNoTracking().Where(x => x.Type == PaymentMethodType.Cash && x.IsActive)
            .OrderByDescending(x => x.Code == "cash").ThenBy(x => x.Name).FirstOrDefaultAsync()
            ?? throw new DomainException("Activa un medio de pago en efectivo.");
        var items = Ticket(order).Lines.Select(l => new CheckoutLine(l.Item.ProductId, l.Item.Quantity,
            ExpectedUnitPrice: l.Price, ExpectedTaxRate: l.TaxRate)).ToArray();
        var payments = new List<CheckoutPaymentLine> { new(cash.Id, cashAmount, CashReceived: cashReceived) };
        if (secondMethod is Guid methodId)
            payments.Add(new(methodId, secondAmount, string.IsNullOrWhiteSpace(reference) ? null : reference.Trim()));
        var request = new CheckoutRequest(null, PaymentMethod.Cash, items, order.Id, DiningRegister,
            payments, PriceListId: register.DefaultPriceListId);
        var sale = await CheckoutCoreAsync(request, DiningActor, SaleOrigin.PointOfSale, null, default, diningOrderId: id);
        return sale.Id;
    }
}
