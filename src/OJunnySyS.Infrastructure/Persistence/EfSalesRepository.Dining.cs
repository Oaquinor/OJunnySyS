using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Audit;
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
            let quantity = db.WarehouseStocks.Where(s => s.WarehouseId == register.WarehouseId && s.ProductId == p.Id)
                .Select(s => s.Quantity).FirstOrDefault()
            where p.IsActive && (quantity > 0 || db.DiningRecipes.Any(r => r.ActiveDishId == p.Id)) &&
                (term == "" || p.Name.Contains(term) || p.Sku.Contains(term))
            orderby p.Name, p.Id
            select new DiningProduct(p.Id, p.DisplayName, p.Sku, quantity)).Take(50).ToListAsync();
        var orders = await db.DiningOrders.AsNoTracking().Where(x => x.OccupiedTable != null)
            .OrderBy(x => x.TableNumber).ToListAsync();
        var open = await db.CashSessions.AnyAsync(x => x.RegisterCode == DiningRegister && x.Status == CashSessionStatus.Open);
        var tenders = await db.TenantPaymentMethods.AsNoTracking()
            .Where(m => m.IsActive && m.Type != PaymentMethodType.Cash)
            .OrderBy(m => m.Name).Select(m => new DiningTender(m.Id, m.Name)).ToListAsync();
        return new(tenders, products, orders.Select(Ticket).ToArray(), open);
    }

    public async Task SendOrderAsync(int table, IReadOnlyList<DiningItem> items, Guid? existing = null, long revision = 0)
    {
        if (items.Count is < 1 or > 100 || items.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0) ||
            items.Select(x => x.ProductId).Distinct().Count() != items.Count)
            throw new DomainException("Usa entre 1 y 100 artículos distintos con cantidades positivas.");
        await using var db = await CreateDbContextAsync(default);
        var register = await RequireDiningAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = existing.HasValue ? await LockDiningAsync(db, existing.Value, default) : null;
        order?.CheckRevision(revision);
        if (order != null && order.TableNumber != table)
            throw new DomainException("La mesa seleccionada cambió.");
        var previous = order == null ? new List<DiningLine>() : Ticket(order).Lines.Select(l =>
            l with { Prepared = l.Prepared || order.Ready.HasFlag(l.Item.Station) }).ToList();
        if (previous.Count + items.Count > 100)
            throw new DomainException("La cuenta admite hasta 100 líneas.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId);
        var profiles = await db.TaxProfiles.AsNoTracking().ToDictionaryAsync(x => x.Id);
        var ids = items.Select(x => x.ProductId).ToArray();
        var versions = await db.DiningRecipes.AsNoTracking().Where(r => r.ActiveDishId != null && ids.Contains(r.DishId))
            .ToDictionaryAsync(r => r.DishId, r => r.Id);
        var catalog = await db.Products.AsNoTracking().Where(x => x.IsActive && ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var lines = new List<DiningLine>();
        var stations = PrepStation.None;
        foreach (var item in items)
        {
            var prior = previous.Where(l => !l.PaidSaleId.HasValue && l.Item.ProductId == item.ProductId).ToList();
            Guid? recipeId = prior.Count != 0 ? prior[0].RecipeId : versions.TryGetValue(item.ProductId, out var version) ? version : null;
            if (item.Station is not (PrepStation.Kitchen or PrepStation.Bar) ||
                !catalog.TryGetValue(item.ProductId, out var product))
                throw new DomainException("Revisa los artículos, su estación y las existencias disponibles.");
            var price = await ResolveLinePricingAsync(db, product, null, register.DefaultPriceListId,
                tenant.DefaultTaxRate, profiles, default);
            if (prior.Any(l => l.Price != price.UnitPrice || l.TaxRate != price.TaxRate))
                throw new DomainException("El precio o impuesto cambió para un artículo de la mesa.");
            var quantity = SumQuantities(prior.Select(l => l.Item.Quantity).Append(item.Quantity));
            var line = new SaleLine(product.Id, product.Sku, product.DisplayName, price.UnitPrice, quantity,
                price.TaxRate, dgiiTaxIndicator: price.DgiiTaxIndicator);
            lines.Add(new(item, product.DisplayName, price.UnitPrice, price.TaxRate,
                line.TaxAmount - prior.Sum(l => l.Tax),
                line.LineTotal + line.TaxAmount - prior.Sum(l => l.Total), AddedBy: DiningActor, RecipeId: recipeId));
            stations |= item.Station;
        }
        await ValidateDiningStockAsync(db, register.WarehouseId, previous.Concat(lines).Where(l => !l.PaidSaleId.HasValue));
        if (order == null)
            db.DiningOrders.Add(new DiningOrder(tenantId, table, DiningActor, JsonSerializer.Serialize(lines), stations, lines.Sum(l => l.Total)));
        else
            order.Append(revision, JsonSerializer.Serialize(previous.Concat(lines)), stations, lines.Sum(l => l.Total));
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 })
        {
            throw new DomainException("Esta mesa ya tiene una cuenta abierta. Actualiza las mesas.");
        }
    }

    private static async Task ValidateDiningStockAsync(StoreDbContext db, Guid warehouseId, IEnumerable<DiningLine> pending)
    {
        var groups = pending.GroupBy(l => l.Item.ProductId).ToArray();
        var recipeIds = groups.SelectMany(g => g.Select(l => l.RecipeId)).OfType<Guid>().Distinct().ToArray();
        var recipes = await db.DiningRecipes.AsNoTracking().Where(r => recipeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        var required = new Dictionary<Guid, decimal>();
        void Add(Guid id, decimal units) => required[id] = SumQuantities(new[] { required.GetValueOrDefault(id), units });

        foreach (var group in groups)
        {
            var versions = group.Select(l => l.RecipeId).Distinct().ToArray();
            if (versions.Length != 1)
                throw new DomainException("La comanda contiene versiones incompatibles de una receta.");
            var quantity = SumQuantities(group.Select(l => l.Item.Quantity));
            if (versions[0] is not Guid recipeId)
            {
                Add(group.Key, quantity);
                continue;
            }
            if (!recipes.TryGetValue(recipeId, out var recipe) || recipe.DishId != group.Key)
                throw new DomainException("No se encontró la versión de la receta de la comanda.");
            foreach (var part in recipe.Parts())
                Add(part.ProductId, part.Required(quantity));
        }

        var stockIds = required.Keys.ToArray();
        var active = await db.Products.AsNoTracking().Where(p => p.IsActive && stockIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Sku }).ToDictionaryAsync(p => p.Id, p => p.Sku);
        var balances = await db.WarehouseStocks.AsNoTracking()
            .Where(s => s.WarehouseId == warehouseId && stockIds.Contains(s.ProductId))
            .ToDictionaryAsync(s => s.ProductId, s => s.Quantity);
        foreach (var (id, quantity) in required)
        {
            if (!active.TryGetValue(id, out var sku))
                throw new DomainException("Un producto o insumo de la comanda ya no está activo.");
            if (balances.GetValueOrDefault(id) < quantity)
                throw new DomainException($"Existencias insuficientes de {sku} para el consumo acumulado de esta mesa.");
        }
        // This is an availability check, not a reservation. Checkout still locks and consumes actual stock.
    }

    private static async Task<DiningOrder> LockDiningAsync(StoreDbContext db, Guid id, CancellationToken ct) =>
        await db.DiningOrders.FromSqlInterpolated($"SELECT * FROM DiningOrders WHERE TenantId = {db.CurrentTenantId} AND Id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw new DomainException("La comanda no está disponible.");

    public async Task MoveAsync(Guid id, long revision, int destination)
    {
        try
        {
            // The unique tenant/occupied table index arbitrates simultaneous moves and openings.
            await ChangeOrderAsync(id, revision, order => order.MoveTo(destination));
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 })
        {
            throw new DomainException("La mesa de destino está ocupada. Actualiza las mesas y elige otra.");
        }
    }

    public Task PrepareAsync(Guid id, long revision, PrepStation station) =>
        ChangeOrderAsync(id, revision, order =>
        {
            var lines = Ticket(order).Lines.ToArray();
            if (!order.Stations.HasFlag(station))
                throw new DomainException("La estación no corresponde a esta comanda.");
            if (order.Ready.HasFlag(station)) return;

            var pending = lines.Where(line => line.Item.Station == station && !line.PaidSaleId.HasValue).ToArray();
            if (pending.Length == 0)
                throw new DomainException("No hay artículos pendientes en esta estación.");
            var updated = lines.Select(line => line.Item.Station == station && !line.PaidSaleId.HasValue
                ? line with { Prepared = true } : line).ToArray();
            order.RecordPreparation(station, JsonSerializer.Serialize(updated), stationComplete: true);
        }, PreparationPermission(station), preparedStation: station);

    public Task PrepareLineAsync(Guid id, long revision, PrepStation station, int lineIndex) =>
        ChangeOrderAsync(id, revision, order =>
        {
            var lines = Ticket(order).Lines.ToArray();
            if (lineIndex < 0 || lineIndex >= lines.Length ||
                lines[lineIndex].Item.Station != station || lines[lineIndex].PaidSaleId.HasValue ||
                lines[lineIndex].Prepared || order.Ready.HasFlag(station))
                throw new DomainException("El artículo ya no está pendiente en esta estación.");
            lines[lineIndex] = lines[lineIndex] with { Prepared = true };
            var complete = lines.Where(line => line.Item.Station == station && !line.PaidSaleId.HasValue)
                .All(line => line.Prepared);
            order.RecordPreparation(station, JsonSerializer.Serialize(lines), complete);
        }, PreparationPermission(station), preparedStation: station, preparedLineIndex: lineIndex);

    private static string PreparationPermission(PrepStation station) => station switch
    {
        PrepStation.Kitchen => TenantPermissions.RestaurantKitchenPrepare,
        PrepStation.Bar => TenantPermissions.RestaurantBarPrepare,
        _ => throw new DomainException("La estación de preparación no es válida.")
    };

    public Task CancelOrderAsync(Guid id, long revision, string reason) => ChangeOrderAsync(id, revision, o =>
    {
        if (Ticket(o).Lines.Any(l => l.PaidSaleId.HasValue))
            throw new DomainException("La mesa tiene cobros registrados. Liquida los artículos pendientes.");
        o.Cancel(DiningActor, reason);
    });

    private async Task ChangeOrderAsync(Guid id, long revision, Action<DiningOrder> update,
        string? additionalPermission = null, PrepStation? preparedStation = null, int? preparedLineIndex = null)
    {
        await using var db = await CreateDbContextAsync(default);
        await RequireDiningAsync(db);
        if (additionalPermission is not null)
            await PosActorAuthorization.RequireCanUseAsync(db, tenantContext, tenantContext.GetRequiredTenantId(),
                DiningActor, businessClock.UtcNow, default, additionalPermission);
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = await LockDiningAsync(db, id, default);
        order.CheckRevision(revision);
        update(order);
        if (preparedStation is PrepStation station)
        {
            db.TenantAuditEvents.Add(new TenantAuditEvent(
                tenantContext.GetRequiredTenantId(), DiningActor, null, AuditAction.Updated,
                "Restaurante", station == PrepStation.Kitchen ? "Cocina" : "Barra",
                nameof(DiningOrder), id, businessClock.UtcNow, "Succeeded", null,
                "RestaurantPreparationRecorded", System.Diagnostics.Activity.Current?.TraceId.ToString(),
                JsonSerializer.Serialize(new[] { "Estación", "Artículo" }),
                JsonSerializer.Serialize(new { Station = station.ToString(), LineIndex = preparedLineIndex })));
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static void ApplyDiningPayment(DiningOrder order, Sale sale, Guid actor)
    {
        var lines = Ticket(order).Lines;
        var quantities = sale.Lines.ToDictionary(l => l.ProductId, l => l.Quantity);
        var selected = lines.Where(l => !l.PaidSaleId.HasValue && quantities.ContainsKey(l.Item.ProductId)).ToList();
        if (selected.Sum(l => l.Total) != sale.Total || quantities.Any(q =>
                selected.Where(l => l.Item.ProductId == q.Key).Sum(l => l.Item.Quantity) != q.Value))
            throw new DomainException("La cuenta cambió. Actualiza las mesas antes de cobrar.");
        var updated = lines.Select(l => !l.PaidSaleId.HasValue && quantities.ContainsKey(l.Item.ProductId)
            ? l with { PaidSaleId = sale.Id, Prepared = true } : l);
        order.RecordPayment(sale.Id, actor, sale.Total, JsonSerializer.Serialize(updated));
    }

    public async Task<Guid> PayOrderAsync(Guid id, long revision, Guid idempotencyKey, decimal cashReceived, Guid? secondMethod = null, decimal secondAmount = 0, string? reference = null, IReadOnlyCollection<Guid>? products = null)
    {
        if (idempotencyKey == Guid.Empty)
            throw new DomainException("La clave de idempotencia del cobro es obligatoria.");

        await using var db = await CreateDbContextAsync(default);
        var register = await RequireDiningAsync(db);
        var order = await db.DiningOrders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new DomainException("La mesa no existe.");

        var previousSale = await db.Sales.AsNoTracking().AsSplitQuery()
            .Include(x => x.Lines).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey);
        if (previousSale is not null)
        {
            var ticketLines = Ticket(order).Lines;
            var linkedLines = ticketLines.Where(line => line.PaidSaleId == previousSale.Id).ToArray();
            var linkedToOrder = order.SaleId == previousSale.Id || linkedLines.Length > 0;
            if (!linkedToOrder)
                throw new DomainException("La clave de cobro ya pertenece a otra operación.");

            var linkedQuantities = linkedLines.GroupBy(line => line.Item.ProductId)
                .ToDictionary(group => group.Key, group => group.Sum(line => line.Item.Quantity));
            var saleQuantities = previousSale.Lines.GroupBy(line => line.ProductId)
                .ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
            var selectedProducts = products?.ToHashSet();
            var cashPayment = previousSale.Payments.SingleOrDefault(payment => payment.Type == PaymentMethodType.Cash);
            var nonCashPayment = previousSale.Payments.SingleOrDefault(payment => payment.Type != PaymentMethodType.Cash);
            var normalizedReference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
            if (linkedQuantities.Count != saleQuantities.Count || linkedQuantities.Any(pair =>
                    !saleQuantities.TryGetValue(pair.Key, out var quantity) || quantity != pair.Value) ||
                (selectedProducts is not null && (selectedProducts.Count != products!.Count ||
                    !selectedProducts.SetEquals(saleQuantities.Keys))) ||
                (selectedProducts is null && ticketLines.Any(line => line.PaidSaleId is null)) ||
                cashReceived != (cashPayment?.CashReceived ?? 0m) ||
                secondMethod != nonCashPayment?.PaymentMethodId ||
                secondAmount != (nonCashPayment?.Amount ?? 0m) ||
                !string.Equals(normalizedReference, nonCashPayment?.Reference, StringComparison.Ordinal))
                throw new DomainException("La clave de cobro ya se usó con otros artículos o importes. Actualiza la mesa antes de intentar otro cobro.");

            var replay = new CheckoutRequest(previousSale.CustomerId, previousSale.PaymentMethod,
                previousSale.Lines.Select(line => new CheckoutLine(line.ProductId, line.Quantity, line.DiscountPercent,
                    line.UnitPrice, line.TaxRate)).ToArray(), idempotencyKey, previousSale.RegisterCode,
                previousSale.Payments.Select(payment => new CheckoutPaymentLine(payment.PaymentMethodId, payment.Amount,
                    payment.Reference, payment.CashReceived)).ToArray(), previousSale.SellerUserId, previousSale.DueDate,
                PriceListId: previousSale.PriceListId, FiscalNcfType: previousSale.FiscalNcfType);
            var replayedSale = await CheckoutCoreAsync(replay, DiningActor, SaleOrigin.PointOfSale, null, default,
                diningOrderId: id, diningRevision: revision);
            return replayedSale.Id;
        }

        order.CheckRevision(revision);
        var pending = Ticket(order).Lines.Where(l => l.PaidSaleId == null).ToList();
        var selection = pending.Where(l => products == null || products.Contains(l.Item.ProductId)).ToList();
        var due = selection.Sum(l => l.Total);
        if (order.Ready != order.Stations || due <= 0 || pending.Sum(l => l.Total) != order.Total ||
            (products != null && selection.Select(l => l.Item.ProductId).Distinct().Count() != products.Count))
            throw new DomainException("Selecciona artículos pendientes de esta mesa.");
        if (order.OccupiedTable == null || order.Ready != order.Stations)
            throw new DomainException("Confirma la preparación antes de cobrar.");

        var nonCash = secondMethod is Guid methodId
            ? await db.TenantPaymentMethods.AsNoTracking().SingleOrDefaultAsync(method => method.Id == methodId && method.IsActive && method.Type != PaymentMethodType.Cash)
                ?? throw new DomainException("Selecciona un segundo medio activo distinto de efectivo.")
            : null;
        var plan = DiningPaymentPlanRules.Create(due, cashReceived, nonCash?.Type, secondAmount);
        var items = selection.Select(l => new CheckoutLine(l.Item.ProductId, l.Item.Quantity,
            ExpectedUnitPrice: l.Price, ExpectedTaxRate: l.TaxRate)).ToArray();
        var payments = new List<CheckoutPaymentLine>();
        if (plan.CashAmount > 0)
        {
            var cash = await db.TenantPaymentMethods.AsNoTracking().Where(method => method.Type == PaymentMethodType.Cash && method.IsActive)
                .OrderByDescending(method => method.Code == "cash").ThenBy(method => method.Name).FirstOrDefaultAsync()
                ?? throw new DomainException("Activa un medio de pago en efectivo.");
            payments.Add(new(cash.Id, plan.CashAmount, CashReceived: plan.CashReceived));
        }
        if (secondMethod is Guid selectedMethodId)
            payments.Add(new(selectedMethodId, secondAmount, string.IsNullOrWhiteSpace(reference) ? null : reference.Trim()));
        var request = new CheckoutRequest(null, plan.CheckoutMethod, items, idempotencyKey, DiningRegister,
            payments, PriceListId: register.DefaultPriceListId);
        var sale = await CheckoutCoreAsync(request, DiningActor, SaleOrigin.PointOfSale, null, default, diningOrderId: id, diningRevision: revision);
        return sale.Id;
    }
}
