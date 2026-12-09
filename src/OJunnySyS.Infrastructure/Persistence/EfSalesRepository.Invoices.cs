using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfSalesRepository
{
    public async Task<Sale> IssueAsync(IssueSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default)
    {
        var receipts = GetInitialReceipts(request);
        await using (var db = await CreateDbContextAsync(ct))
        {
            await RequireInvoiceAccessAsync(db, actorId, ct);
            if (receipts.Count > 0 && !await TenantPermissionQueries.UsersWithPermission(db,
                    tenantContext.GetRequiredTenantId(), TenantPermissions.ReceivablesManage, businessClock.UtcNow).AnyAsync(x => x.Id == actorId, ct))
                throw new TenantAccessException("El cobro inicial requiere permiso de cuentas por cobrar.");
        }
        var invoice = request.Invoice;
        var checkout = new CheckoutRequest(invoice.CustomerId, PaymentMethod.Credit, invoice.Lines,
            request.IdempotencyKey, invoice.RegisterCode, [], invoice.SellerUserId, invoice.DueDate,
            PriceListId: invoice.PriceListId, FiscalNcfType: invoice.FiscalNcfType);
        return await CheckoutCoreAsync(checkout, actorId, SaleOrigin.AdministrativeInvoice, request.ExpectedPricingVersion, ct, request.DraftId, request.ExpectedDraftRevision,
            System.Text.Json.JsonSerializer.Serialize(invoice), request.InitialReceipt, request.InitialReceipts);
    }

    public async Task<SalesInvoicePreview> PrepareAsync(PrepareSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        await RequireInvoiceAccessAsync(db, actorId, ct);
        var tenantId = tenantContext.GetRequiredTenantId();
        if (request.Lines.Any(x => x.DiscountPercent > 0m))
            await RequireDiscountAccessAsync(db, actorId, ct);
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        var register = await db.PosRegisters.AsNoTracking().SingleOrDefaultAsync(x => x.Code == registerCode && x.IsActive, ct)
            ?? throw new DomainException("El punto de facturación no existe o está inactivo.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, actorId, ct);
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == register.WarehouseId && x.IsActive, ct)
            ?? throw new DomainException("El almacén del punto de facturación está inactivo.");
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.CustomerId && x.IsActive, ct)
            ?? throw new DomainException("El cliente no existe o está inactivo.");
        await ResolveSellerNameAsync(db, tenantId, request.SellerUserId, ct);
        var fiscalType = string.IsNullOrWhiteSpace(request.FiscalNcfType) ? null : request.FiscalNcfType.Trim().ToUpperInvariant();
        if (fiscalType is not null and not ("B01" or "B02")) throw new DomainException("Selecciona un tipo NCF B01 o B02 válido.");
        var list = request.PriceListId is { } listId
            ? await db.PriceLists.AsNoTracking().SingleOrDefaultAsync(x => x.Id == listId && x.IsActive, ct)
                ?? throw new DomainException("La lista de precios no existe o está inactiva.")
            : null;
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, ct);
        var taxProfiles = await db.TaxProfiles.AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        var lines = new List<SaleLine>();
        foreach (var group in request.Lines.GroupBy(x => x.ProductId).OrderBy(x => x.Key))
        {
            var discounts = group.Select(x => x.DiscountPercent).Distinct().ToArray();
            if (discounts.Length != 1) throw new DomainException("Un mismo artículo debe tener un único descuento.");
            var quantity = SumQuantities(group.Select(x => x.Quantity));
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == group.Key && x.IsActive, ct)
                ?? throw new DomainException("Uno de los artículos no está disponible.");
            var available = await db.WarehouseStocks.AsNoTracking().Where(x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id)
                .Select(x => (int?)x.Quantity).SingleOrDefaultAsync(ct) ?? 0;
            if (available < quantity) throw new DomainException($"Existencia insuficiente de {product.DisplayName} en {warehouse.Name}.");
            var pricing = await ResolveLinePricingAsync(db, product, null, list?.Id, tenant.DefaultTaxRate, taxProfiles, ct);
            lines.Add(new SaleLine(product.Id, product.Sku, product.DisplayName, pricing.UnitPrice, quantity,
                pricing.TaxRate, discountPercent: discounts[0], dgiiTaxIndicator: pricing.DgiiTaxIndicator));
        }
        var subtotal = lines.Sum(x => x.LineTotal); var tax = lines.Sum(x => x.TaxAmount);
        return new(customer.FullName, register.Name, warehouse.Name,
            lines.Select(x => new SalesInvoicePreviewLine(x.ProductId, x.Sku, x.ProductName, x.Quantity,
                x.UnitPrice, x.TaxRate, x.LineTotal, x.TaxAmount, x.LineTotal + x.TaxAmount, x.DiscountPercent, x.DiscountAmount)).ToArray(),
            subtotal, tax, subtotal + tax, SalesInvoicePricing.Version(lines));
    }

    private async Task RequireInvoiceAccessAsync(StoreDbContext db, Guid actorId, CancellationToken ct)
    {
        if (tenantContext.CurrentUserId != actorId || !await TenantPermissionQueries.UsersWithPermission(db,
                tenantContext.GetRequiredTenantId(), TenantPermissions.SalesInvoicesManage, businessClock.UtcNow)
                .AnyAsync(user => user.Id == actorId, ct))
            throw new TenantAccessException("Tu usuario no tiene un rol activo con permiso de facturación administrativa.");
    }

    private async Task RequireDiscountAccessAsync(StoreDbContext db, Guid actorId, CancellationToken ct)
    {
        var prefix = TenantRoleIdentity.CustomRolePrefix(tenantContext.GetRequiredTenantId());
        var allowed = await (from membership in db.UserRoles
            join role in db.Roles on membership.RoleId equals role.Id
            where membership.UserId == actorId && role.Name != null &&
                (role.Name == AppRoles.Administrator || role.Name == AppRoles.Manager ||
                 (role.Name.StartsWith(prefix) &&
                  db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && claim.ClaimValue == TenantPermissions.DiscountsApply) &&
                  !db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantRoleIdentity.ActiveClaimType && claim.ClaimValue == "false")))
            select role.Id).AnyAsync(ct);
        if (!allowed)
            throw new DomainException("Tu usuario no tiene permiso para aplicar descuentos.");
    }

    private static IReadOnlyList<CustomerReceiptRequest> GetInitialReceipts(IssueSalesInvoiceRequest request)
    {
        if (request.InitialReceipt is not null && request.InitialReceipts is not null)
            throw new DomainException("Usa un cobro inicial o un conjunto de cobros, no ambos.");
        var receipts = request.InitialReceipts ?? (request.InitialReceipt is { } receipt ? [receipt] : []);
        if (request.InitialReceipts is not null && receipts.Count is < 1 or > 10)
            throw new DomainException("Selecciona entre uno y diez medios para el cobro inicial.");
        if (receipts.Any(x => x is null || x.IdempotencyKey == Guid.Empty || x.PaymentMethodId == Guid.Empty || x.Amount <= 0m || x.Amount != decimal.Round(x.Amount, 2)) ||
            receipts.Select(x => x.IdempotencyKey).Distinct().Count() != receipts.Count ||
            receipts.Select(x => x.PaymentMethodId).Distinct().Count() != receipts.Count)
            throw new DomainException("Cada cobro requiere clave y medio únicos e importe positivo con hasta dos decimales.");
        return receipts;
    }

    private static Guid? InitialCollectionKey(CustomerReceiptRequest? single, IReadOnlyList<CustomerReceiptRequest>? batch)
    {
        if (batch is null) return single?.IdempotencyKey;
        var canonical = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(batch.OrderBy(x => x.IdempotencyKey).Select(x => new {
            x.IdempotencyKey, x.PaymentMethodId,
            Amount = x.Amount.ToString("G29", System.Globalization.CultureInfo.InvariantCulture),
            Reference = string.IsNullOrWhiteSpace(x.Reference) ? null : x.Reference.Trim(),
            Register = PosRegister.NormalizeCode(x.RegisterCode)
        }));
        return new Guid(System.Security.Cryptography.SHA256.HashData(canonical).AsSpan(0, 16));
    }

    private static void EnsureInitialReceiptReplay(Sale sale, CustomerReceiptRequest? single, IReadOnlyList<CustomerReceiptRequest>? batch)
    {
        if (sale.InitialReceiptIdempotencyKey != InitialCollectionKey(single, batch))
            throw new DomainException("La clave de emisión ya pertenece a otra configuración de cobro inicial.");
        foreach (var request in batch ?? (single is not null ? [single] : []))
        {
            var receipt = sale.Receipts.SingleOrDefault(x => x.IdempotencyKey == request.IdempotencyKey);
            if (receipt is null || receipt.ReceivedByUserId != sale.CashierUserId || receipt.Amount != request.Amount ||
                receipt.PaymentMethodId != request.PaymentMethodId || receipt.Reference != (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim()))
                throw new DomainException("El cobro inicial no coincide con la emisión original.");
        }
    }

    private static void EnsureInvoiceReview(Sale sale, SaleOrigin origin, string? version)
    {
        if (sale.Origin != origin) throw new DomainException("La clave de operación pertenece a otro flujo de venta.");
        if (origin == SaleOrigin.AdministrativeInvoice && (string.IsNullOrWhiteSpace(version) || SalesInvoicePricing.Version(sale.Lines) != version))
            throw new ConcurrencyConflictException("Los precios o impuestos cambiaron. Revisa los importes antes de emitir la factura.");
    }

    private static async Task<LinePricing> ResolveLinePricingAsync(StoreDbContext db, Product product, SalesQuoteLine? quoteLine,
        Guid? priceListId, decimal defaultTaxRate, IReadOnlyDictionary<Guid, TaxProfile> taxProfiles, CancellationToken ct)
    {
        var profile = quoteLine is null && product.TaxProfileId is { } taxProfileId
            ? taxProfiles.GetValueOrDefault(taxProfileId) ?? throw new DomainException("El perfil de impuesto del producto no está disponible.")
            : null;
        var rate = quoteLine?.TaxRate ?? profile?.Rate ?? product.TaxRateOverride ?? defaultTaxRate;
        var indicator = profile?.Rate == rate ? profile.DgiiTaxIndicator : null;
        var price = priceListId is null ? null : await db.ProductPrices.AsNoTracking()
            .Where(x => x.PriceListId == priceListId && x.ProductId == product.Id)
            .Select(x => (decimal?)x.UnitPrice).SingleOrDefaultAsync(ct);
        return new(quoteLine?.UnitPrice ?? price ?? product.UnitPrice, rate, indicator);
    }

    private sealed record LinePricing(decimal UnitPrice, decimal TaxRate, DgiiTaxIndicator? DgiiTaxIndicator);
}
