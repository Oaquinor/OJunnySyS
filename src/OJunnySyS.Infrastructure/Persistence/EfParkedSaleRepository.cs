using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfParkedSaleRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess, IBusinessClock businessClock) : IParkedSaleRepository
{
    public async Task<IReadOnlyList<ParkedSale>> GetParkedSalesAsync(string registerCode, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        registerCode = PosRegister.NormalizeCode(registerCode);
        var userId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para consultar las ventas pendientes.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await PosActorAuthorization.RequireCanUseAsync(db, tenantContext, tenantId, userId, DateTimeOffset.UtcNow, cancellationToken);
        var register = await db.PosRegisters.SingleOrDefaultAsync(x => x.Code == registerCode && x.IsActive, cancellationToken)
            ?? throw new DomainException("El terminal seleccionado no existe o está inactivo.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, userId, cancellationToken);
        return await db.ParkedSales.AsNoTracking().Include(x => x.Lines)
            .Where(x => x.RegisterCode == registerCode && x.Status == ParkedSaleStatus.Parked)
            .OrderBy(x => x.CreatedAtUtc).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<ParkedSale> ParkSaleAsync(ParkSaleRequest request, Guid cashierUserId, CancellationToken cancellationToken = default)
    {
        if (request.IdempotencyKey == Guid.Empty || cashierUserId == Guid.Empty || request.Lines.Count is < 1 or > 200)
            throw new DomainException("La venta en espera debe incluir una clave, cajero y hasta 200 productos.");
        if (request.IntentSchemaVersion != 1 || request.PaymentMethod is null)
            throw new DomainException("Actualiza el POS para guardar las condiciones comerciales de la venta.");
        if (request.PaymentMethod == PaymentMethod.Credit && (request.CustomerId is null || request.DueDate is null))
            throw new DomainException("Una venta a crédito requiere cliente y vencimiento antes de guardarla en espera.");
        var today = DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime);
        if (request.PaymentMethod == PaymentMethod.Credit && request.DueDate < today)
            throw new DomainException("El vencimiento del crédito no puede ser anterior a hoy.");
        if (request.PaymentMethod != PaymentMethod.Credit && request.DueDate is not null)
            throw new DomainException("El vencimiento solo aplica a ventas a crédito.");
        var fiscalNcfType = string.IsNullOrWhiteSpace(request.FiscalNcfType) ? null : request.FiscalNcfType.Trim().ToUpperInvariant();
        if (fiscalNcfType is not null and not ("B01" or "B02")) throw new DomainException("El comprobante POS seleccionado no es válido.");
        if (request.Lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0 || x.DiscountPercent is < 0 or > 100) ||
            request.Lines.Select(x => x.ProductId).Distinct().Count() != request.Lines.Count)
            throw new DomainException("Revisa los artículos, cantidades y descuentos antes de guardar la venta en espera.");
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PosActorAuthorization.RequireCanUseAsync(db, tenantContext, tenantId, cashierUserId, DateTimeOffset.UtcNow, cancellationToken);
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {registerCode} AND IsActive = 1 FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El terminal seleccionado no existe o está inactivo.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, cashierUserId, cancellationToken);
        var existing = await db.ParkedSales.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (existing is not null)
        {
            EnsureSameParkRequest(existing, request, cashierUserId, registerCode);
            await transaction.CommitAsync(cancellationToken);
            return existing;
        }

        var cashier = await db.Users.SingleOrDefaultAsync(x => x.Id == cashierUserId && x.TenantId == tenantId && x.EmailConfirmed &&
            (x.LockoutEnd == null || x.LockoutEnd <= DateTimeOffset.UtcNow), cancellationToken)
            ?? throw new DomainException("El cajero no está activo y confirmado en esta empresa.");
        string customerName = "Consumidor final";
        if (request.CustomerId is { } customerId)
        {
            var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El cliente no existe o está inactivo en esta empresa.");
            customerName = customer.FullName;
        }

        string? sellerName = null;
        if (request.SellerUserId is { } sellerId)
            sellerName = await PosSellerAuthorization.RequireActiveSellerNameAsync(db, tenantId, sellerId, cancellationToken);

        if (request.Lines.Any(x => x.DiscountPercent > 0))
            await PosDiscountAuthorization.RequireCanApplyAsync(db, tenantId, cashier.Id, cancellationToken);

        var selectedPriceList = request.PriceListId is { } priceListId
            ? await db.PriceLists.SingleOrDefaultAsync(x => x.Id == priceListId && x.IsActive, cancellationToken)
                ?? throw new DomainException("La lista seleccionada no existe o está inactiva.")
            : null;
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
            ?? throw new DomainException("No se encontró la empresa activa.");
        if (fiscalNcfType is not null && !await db.NcfSequences.AnyAsync(x => x.Type == fiscalNcfType && x.IsActive &&
            x.NextNumber <= x.LastNumber && x.ValidThrough >= today, cancellationToken))
            throw new DomainException($"No hay un rango {fiscalNcfType} vigente y disponible para guardar esta venta.");

        var productIds = request.Lines.Select(x => x.ProductId).ToArray();
        var products = await db.Products.Where(x => productIds.Contains(x.Id) && x.IsActive).ToDictionaryAsync(x => x.Id, cancellationToken);
        if (products.Count != productIds.Length) throw new DomainException("Uno o más productos ya no están activos en esta empresa.");
        var productPrices = selectedPriceList is null ? new Dictionary<Guid, decimal>() : await db.ProductPrices
            .Where(x => x.PriceListId == selectedPriceList.Id && productIds.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, x => x.UnitPrice, cancellationToken);
        var taxProfileIds = products.Values.Where(x => x.TaxProfileId is not null).Select(x => x.TaxProfileId!.Value).Distinct().ToArray();
        var taxProfiles = await db.TaxProfiles.Where(x => taxProfileIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var stockRows = await db.WarehouseStocks.Where(x => x.WarehouseId == register.WarehouseId && productIds.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, cancellationToken);
        foreach (var line in request.Lines)
        {
            if (!stockRows.TryGetValue(line.ProductId, out var stock)) throw new DomainException("No hay saldo de inventario para uno de los productos en este terminal.");
            if (line.Quantity > stock.Quantity) throw new DomainException($"La cantidad de {products[line.ProductId].Name} supera el stock disponible al guardar.");
        }

        var parkedId = Guid.NewGuid();
        decimal estimatedTotal = 0m;
        var parkedLines = request.Lines.OrderBy(x => x.ProductId).Select(line =>
        {
            var product = products[line.ProductId];
            var unitPrice = productPrices.GetValueOrDefault(product.Id, product.UnitPrice);
            var taxRate = product.TaxProfileId is { } profileId
                ? taxProfiles.GetValueOrDefault(profileId)?.Rate ?? throw new DomainException("El impuesto del producto ya no está disponible.")
                : product.TaxRateOverride ?? tenant.DefaultTaxRate;
            var gross = decimal.Round(unitPrice * line.Quantity, 2, MidpointRounding.AwayFromZero);
            var discount = decimal.Round(gross * line.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);
            var net = gross - discount;
            estimatedTotal += net + decimal.Round(net * taxRate, 2);
            return new ParkedSaleLine(tenantId, Guid.NewGuid(), parkedId, line.ProductId, product.Sku, product.Name,
                line.Quantity, line.DiscountPercent, unitPrice, taxRate);
        }).ToArray();
        if (request.ProposedSplit is { } split)
        {
            if (request.PaymentMethod != PaymentMethod.Other || split.Length is < 2 or > 10 ||
                split.Any(x => x is null || x.Amount <= 0 || x.Amount > estimatedTotal || decimal.Round(x.Amount, 2) != x.Amount) ||
                split.Sum(x => x.Amount) != decimal.Round(estimatedTotal, 2, MidpointRounding.AwayFromZero))
                throw new DomainException("El reparto debe cubrir exactamente el total de la venta de contado.");
            var ids = split.Select(x => x.PaymentMethodId).ToArray();
            if (ids.Distinct().Count() != ids.Length ||
                await db.TenantPaymentMethods.CountAsync(x => x.TenantId == tenantId && x.IsActive && ids.Contains(x.Id), cancellationToken) != ids.Length)
                throw new DomainException("Selecciona medios activos y diferentes para este reparto.");
        }
        var parked = new ParkedSale(tenantId, parkedId, request.IdempotencyKey, registerCode, cashierUserId,
            request.CustomerId, customerName, request.SellerUserId, sellerName, parkedLines, request.IntentSchemaVersion,
            selectedPriceList?.Id, selectedPriceList?.Name, selectedPriceList?.Revision, request.PaymentMethod.Value,
            request.DueDate, fiscalNcfType, decimal.Round(estimatedTotal, 2, MidpointRounding.AwayFromZero),
            SerializeSplit(request));
        db.ParkedSales.Add(parked);
        // No payments are posted until checkout.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return parked;
    }

    public async Task<ParkedSale> CancelParkedSaleAsync(Guid id, Guid actorUserId, CancelParkedSaleRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty || actorUserId == Guid.Empty) throw new DomainException("La venta en espera y el usuario son obligatorios.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PosActorAuthorization.RequireCanUseAsync(db, tenantContext, tenantId, actorUserId, DateTimeOffset.UtcNow, cancellationToken);
        var parked = await db.ParkedSales.FromSqlInterpolated($"SELECT * FROM ParkedSales WHERE TenantId = {tenantId} AND Id = {id} FOR UPDATE")
            .Include(x => x.Lines).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La venta en espera no existe en esta empresa.");
        var register = await db.PosRegisters.SingleOrDefaultAsync(x => x.Code == parked.RegisterCode && x.IsActive, cancellationToken)
            ?? throw new DomainException("El terminal de esta venta pendiente ya no está disponible.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, actorUserId, cancellationToken);
        parked.Cancel(actorUserId, request.ExpectedRevision);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return parked;
    }

    private static string? SerializeSplit(ParkSaleRequest request) => request.ProposedSplit is null ? null :
        System.Text.Json.JsonSerializer.Serialize(request.ProposedSplit);

    private static void EnsureSameParkRequest(ParkedSale existing, ParkSaleRequest request, Guid cashierUserId, string registerCode)
    {
        var requestedLines = request.Lines.OrderBy(x => x.ProductId).Select(x => (x.ProductId, x.Quantity, x.DiscountPercent)).ToArray();
        var savedLines = existing.Lines.OrderBy(x => x.ProductId).Select(x => (x.ProductId, x.Quantity, x.DiscountPercent)).ToArray();
        if (existing.CashierUserId != cashierUserId || existing.RegisterCode != registerCode || existing.CustomerId != request.CustomerId ||
            existing.SellerUserId != request.SellerUserId || existing.IntentSchemaVersion != request.IntentSchemaVersion ||
            existing.ProposedSplitJson != SerializeSplit(request) || existing.PriceListId != request.PriceListId || existing.PaymentMethod != request.PaymentMethod || existing.DueDate != request.DueDate ||
            existing.FiscalNcfType != request.FiscalNcfType?.Trim().ToUpperInvariant() || !requestedLines.SequenceEqual(savedLines))
            throw new DomainException("La clave ya se utilizó para guardar una venta en espera con otros datos.");
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}
