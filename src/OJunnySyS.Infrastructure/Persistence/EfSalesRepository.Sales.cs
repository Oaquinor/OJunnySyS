using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfSalesRepository
{

    public Task<Sale> CheckoutAsync(CheckoutRequest request, Guid cashierUserId, CancellationToken cancellationToken = default) =>
        CheckoutCoreAsync(request, cashierUserId, SaleOrigin.PointOfSale, null, cancellationToken);

    private async Task<Sale> CheckoutCoreAsync(CheckoutRequest request, Guid cashierUserId, SaleOrigin origin,
        string? expectedPricingVersion, CancellationToken cancellationToken, Guid? invoiceDraftId = null,
        long? expectedDraftRevision = null, string? invoiceDraftJson = null, CustomerReceiptRequest? initialReceipt = null,
        IReadOnlyList<CustomerReceiptRequest>? initialReceipts = null, Guid? diningOrderId = null, long diningRevision = 0, IReadOnlyDictionary<Guid, SalesInvoiceManualPrice>? manualPrices = null)
    {
        if (manualPrices is { Count: > 0 } && origin != SaleOrigin.AdministrativeInvoice) throw new DomainException("Los precios manuales solo están habilitados en facturación administrativa.");
        if (request.Lines.Count == 0) throw new DomainException("Agrega productos antes de cobrar.");
        if (request.Lines.Count > 200 || request.Lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0)) throw new DomainException("La venta debe tener hasta 200 líneas con productos y cantidades válidas.");
        if (request.Lines.Any(x => x.DiscountPercent is < 0 or > 100)) throw new DomainException("Cada descuento debe estar entre 0 y 100 por ciento.");
        if (request.IdempotencyKey == Guid.Empty) throw new DomainException("La clave de idempotencia del cobro es obligatoria.");
        var fiscalNcfType = string.IsNullOrWhiteSpace(request.FiscalNcfType) ? null : request.FiscalNcfType.Trim().ToUpperInvariant();
        if (fiscalNcfType is not null and not ("B01" or "B02")) throw new DomainException("En una venta POS solo se puede emitir NCF B01 o B02.");
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        var receipts = initialReceipts ?? (initialReceipt is not null ? new[] { initialReceipt } : []);
        if (receipts.Any(receipt => origin != SaleOrigin.AdministrativeInvoice ||
            PosRegister.NormalizeCode(receipt.RegisterCode) != registerCode || receipt.IdempotencyKey == Guid.Empty))
            throw new DomainException("El cobro inicial debe usar el mismo punto de facturación y una clave válida.");
        if (request.Payments is null && request.PaymentMethod == PaymentMethod.Credit) throw new DomainException("Las ventas a crédito aún no están habilitadas.");
        if (cashierUserId == Guid.Empty) throw new DomainException("No se pudo identificar al cajero.");
        if (request.SalesQuoteId is not null && request.ParkedSaleId is not null)
            throw new DomainException("Una venta no puede convertir una cotización y una venta en espera al mismo tiempo.");
        if (request.SalesQuoteId is not null && request.PriceListId is not null)
            throw new DomainException("La conversión de una cotización conserva los precios aceptados y no admite otra lista de precios.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {registerCode} AND IsActive = 1 FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El terminal seleccionado no existe o está inactivo.");
        if (origin == SaleOrigin.PointOfSale)
            await PosActorAuthorization.RequireCanUseAsync(db, tenantContext, tenantId, cashierUserId, businessClock.UtcNow,
                cancellationToken, request.SalesQuoteId is null ? TenantPermissions.PosUse : TenantPermissions.SalesQuotesManage);
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, cashierUserId, cancellationToken);
        SalesInvoiceDraft? invoiceDraft = null;
        if (invoiceDraftId is { } draftId)
        {
            invoiceDraft = await db.SalesInvoiceDrafts.FromSqlInterpolated($"SELECT * FROM SalesInvoiceDrafts WHERE TenantId = {tenantId} AND Id = {draftId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El borrador no existe en esta empresa.");
            if (origin != SaleOrigin.AdministrativeInvoice || !InvoiceDraftMatches(invoiceDraft.DocumentJson, invoiceDraftJson))
                throw new ConcurrencyConflictException("Los datos no coinciden con el borrador guardado. Guarda y revisa los cambios antes de emitir.");
            if (invoiceDraft.Status == SalesInvoiceDraftStatus.Cancelled)
                throw new DomainException("El borrador está cancelado.");
            if (invoiceDraft.Status == SalesInvoiceDraftStatus.Draft && invoiceDraft.Revision != expectedDraftRevision)
                throw new ConcurrencyConflictException("El borrador cambió en otra sesión. Recarga antes de emitir.");
        }
        if (request.OfflineDeviceId is { } offlineDeviceId)
        {
            var offlineDevice = await db.PosOfflineDevices.FromSqlInterpolated($"SELECT * FROM PosOfflineDevices WHERE TenantId = {tenantId} AND UserId = {cashierUserId} AND DeviceId = {offlineDeviceId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El dispositivo POS offline no existe o fue revocado.");
            offlineDevice.RecordUse(DateTimeOffset.UtcNow);
        }
        SalesQuote? salesQuote = null;
        if (request.SalesQuoteId is { } quoteId)
        {
            if (request.PaymentMethod != PaymentMethod.Credit || request.Payments is { Count: > 0 } || request.CustomerId is null || request.DueDate is null)
                throw new DomainException("Una cotización se convierte en una venta a crédito con cliente y vencimiento.");
            if (request.Lines.Any(x => x.DiscountPercent != 0m)) throw new DomainException("La conversión debe conservar exactamente los precios aceptados en la cotización.");
            salesQuote = await db.SalesQuotes.FromSqlInterpolated($"SELECT * FROM SalesQuotes WHERE Id = {quoteId} AND TenantId = {tenantId} FOR UPDATE")
                .AsSplitQuery().Include(x => x.Lines).SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("La cotización no existe en esta empresa.");
            if (salesQuote.Status == SalesQuoteStatus.Converted && salesQuote.ConvertedSaleId is { } convertedSaleId)
            {
                var convertedSale = await db.Sales.AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns)
                    .SingleAsync(x => x.Id == convertedSaleId, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return convertedSale;
            }
            if (salesQuote.Status != SalesQuoteStatus.Accepted || request.SalesQuoteRevision != salesQuote.Revision)
                throw new DomainException("La cotización no está aceptada o cambió. Recarga su estado antes de convertirla.");
            var quotedLines = salesQuote.Lines.OrderBy(x => x.ProductId).Select(x => (x.ProductId, x.Quantity)).ToArray();
            var requestedLines = request.Lines.GroupBy(x => x.ProductId).Select(x => (ProductId: x.Key, Quantity: SumQuantities(x.Select(y => y.Quantity)))).OrderBy(x => x.ProductId).ToArray();
            if (salesQuote.CustomerId != request.CustomerId || !quotedLines.SequenceEqual(requestedLines))
                throw new DomainException("El cliente y las cantidades deben coincidir con la cotización aceptada.");
        }
        var priorSale = await db.Sales.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (priorSale is not null)
        {
            EnsureSameCheckout(priorSale, request, cashierUserId, registerCode);
            EnsureInvoiceReview(priorSale, origin, expectedPricingVersion);
            EnsureInitialReceiptReplay(priorSale, initialReceipt, initialReceipts);
            EnsureManualPricesReplay(priorSale, manualPrices);
            if (invoiceDraft is not null && invoiceDraft.IssuedSaleId != priorSale.Id)
                throw new DomainException("La clave de emisión ya pertenece a otra factura.");
            await transaction.CommitAsync(cancellationToken);
            return priorSale;
        }
        if (invoiceDraft?.Status == SalesInvoiceDraftStatus.Issued)
            throw new DomainException("Este borrador ya tiene una factura emitida. Consulta el documento original.");
        if (origin == SaleOrigin.AdministrativeInvoice && request.DueDate < DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime))
            throw new DomainException("El vencimiento no puede ser anterior a hoy.");
        var dining = diningOrderId.HasValue
            ? await LockDiningAsync(db, diningOrderId.Value, cancellationToken)
            : null;
        dining?.CheckRevision(diningRevision);
        if (dining != null && (dining.OccupiedTable == null || register.DefaultPriceListId != request.PriceListId))
            throw new DomainException("La cuenta o tarifa cambió. Actualiza las mesas.");
        ParkedSale? parkedSale = null;
        if (request.ParkedSaleId is { } parkedSaleId)
        {
            parkedSale = await db.ParkedSales.FromSqlInterpolated($"SELECT * FROM ParkedSales WHERE TenantId = {tenantId} AND Id = {parkedSaleId} FOR UPDATE")
                .Include(x => x.Lines).SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("La venta en espera no existe en esta empresa.");
            var requestedLines = request.Lines.OrderBy(x => x.ProductId)
                .Select(x => (x.ProductId, x.Quantity, x.DiscountPercent)).ToArray();
            var parkedLines = parkedSale.Lines.OrderBy(x => x.ProductId)
                .Select(x => (x.ProductId, x.Quantity, x.DiscountPercent)).ToArray();
            if (parkedSale.Status != ParkedSaleStatus.Parked || parkedSale.RegisterCode != registerCode ||
                parkedSale.CustomerId != request.CustomerId || parkedSale.SellerUserId != request.SellerUserId ||
                !requestedLines.SequenceEqual(parkedLines))
                throw new DomainException("La venta en espera cambió, ya se cobró o pertenece a otro terminal. Actualiza el POS.");
            if (parkedSale.IntentSchemaVersion != 1 || parkedSale.PaymentMethod is null ||
                (parkedSale.PaymentMethod != request.PaymentMethod &&
                 !(request.PaymentMethod == PaymentMethod.Other && request.Payments is { Count: > 1 } &&
                   parkedSale.PaymentMethod != PaymentMethod.Credit)) || parkedSale.DueDate != request.DueDate ||
                parkedSale.PriceListId != request.PriceListId || parkedSale.FiscalNcfType != fiscalNcfType)
                throw new ConcurrencyConflictException("Las condiciones guardadas no coinciden con esta venta. Retómala y revísalas antes de cobrar.");
            if (request.Lines.Any(x => x.ExpectedUnitPrice is null || x.ExpectedTaxRate is null) ||
                parkedSale.Lines.Any(x => x.UnitPriceSnapshot is null || x.TaxRateSnapshot is null))
                throw new ConcurrencyConflictException("Falta confirmar el precio y el impuesto vigentes de cada artículo antes de cobrar.");
        }
        if (request.Lines.Any(x => x.DiscountPercent > 0m))
        {
            await RequireDiscountAccessAsync(db, cashierUserId, cancellationToken);
        }
        if (manualPrices is { Count: > 0 }) await RequireManualPriceAccessAsync(db, cashierUserId, cancellationToken);
        var warehouseId = register.WarehouseId;
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("El almacén asignado al terminal no existe o está inactivo.");
        CashSession? cashSession = null;
        if (request.PaymentMethod != PaymentMethod.Credit)
            cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("Abre el turno del terminal seleccionado antes de registrar ventas.");
        priorSale = await LoadSaleByCheckoutKeyAsync(db, tenantId, request.IdempotencyKey, cancellationToken);
        if (priorSale is not null)
        {
            EnsureSameCheckout(priorSale, request, cashierUserId, registerCode);
            EnsureInvoiceReview(priorSale, origin, expectedPricingVersion);
            EnsureInitialReceiptReplay(priorSale, initialReceipt, initialReceipts);
            EnsureManualPricesReplay(priorSale, manualPrices);
            if (invoiceDraft is not null && invoiceDraft.IssuedSaleId != priorSale.Id)
                throw new DomainException("La clave de emisión ya pertenece a otra factura.");
            await transaction.CommitAsync(cancellationToken);
            return priorSale;
        }
        var fiscalNcf = fiscalNcfType is null ? null : await FiscalSequenceAllocator.IssueNcfAsync(db, tenantId,
            fiscalNcfType, DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), cancellationToken);
        var customer = request.CustomerId is { } id
            ? await db.Customers.FromSqlInterpolated($"SELECT * FROM Customers WHERE Id = {id} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            : null;
        if (request.CustomerId is not null && customer is null) throw new DomainException("El cliente seleccionado no existe o está inactivo.");
        var sellerName = await ResolveSellerNameAsync(db, tenantId, request.SellerUserId, cancellationToken);
        var selectedPriceList = request.PriceListId is { } selectedListId
            ? await db.PriceLists.SingleOrDefaultAsync(x => x.Id == selectedListId && x.IsActive, cancellationToken)
                ?? throw new DomainException("La lista de precios no existe o está inactiva en esta empresa.")
            : null;
        if (request.ParkedSaleId is not null && selectedPriceList?.Revision != request.ExpectedPriceListRevision)
            throw new ConcurrencyConflictException("La lista de precios cambió desde que confirmaste la venta. Actualiza el POS y revisa el total nuevamente.");

        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
            ?? throw new DomainException("No se encontró la empresa activa.");
        EnsureManualPriceCurrency(manualPrices, tenant.CurrencyCode);
        var lines = new List<SaleLine>();
        var recipeVersions = dining == null ? new Dictionary<Guid, Guid>() : Ticket(dining).Lines
            .Where(l => l.PaidSaleId == null && l.RecipeId.HasValue)
            .GroupBy(l => l.Item.ProductId).ToDictionary(g => g.Key, g => g.First().RecipeId!.Value);
        var versionIds = recipeVersions.Values.ToArray();
        var recipes = await db.DiningRecipes.AsNoTracking().Where(r => versionIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, cancellationToken);
        var stockMovements = new List<(Product Product, decimal Quantity, decimal WarehouseBalance, InventoryCostSnapshot Cost)>();
        var taxProfilesById = await db.TaxProfiles.AsNoTracking().ToDictionaryAsync(x => x.Id, cancellationToken);
        foreach (var groupedLine in request.Lines.GroupBy(x => x.ProductId).OrderBy(x => x.Key))
        {
            var quantity = SumQuantities(groupedLine.Select(x => x.Quantity));
            if (quantity <= 0) throw new DomainException("La cantidad debe ser mayor que cero.");
            var discounts = groupedLine.Select(x => x.DiscountPercent).Distinct().ToArray();
            if (discounts.Length != 1) throw new DomainException("Un mismo producto no puede tener descuentos distintos dentro de una sola venta.");
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {groupedLine.Key} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("Uno de los productos ya no está disponible.");
            async Task<InventoryCostSnapshot> ConsumeAsync(Product input, decimal units)
            {
                var stock = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {warehouseId} AND ProductId = {input.Id} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);
                if (stock == null || stock.Quantity < units)
                    throw new DomainException($"Existencias insuficientes de {input.Sku} en el almacén de la terminal.");
                stock.Adjust(-units);
                var snapshot = input.ConsumeInventory(units);
                stockMovements.Add((input, units, stock.Quantity, snapshot));
                return snapshot;
            }

            InventoryCostSnapshot costSnapshot;
            if (recipeVersions.TryGetValue(product.Id, out var recipeId))
            {
                if (!recipes.TryGetValue(recipeId, out var recipe) || recipe.DishId != product.Id)
                    throw new DomainException("No se encontró la versión de la receta de la comanda.");
                decimal ingredientCost = 0;
                foreach (var part in recipe.Parts().OrderBy(x => x.ProductId))
                {
                    var ingredient = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {part.ProductId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                        ?? throw new DomainException("Un insumo de la receta ya no está activo.");
                    var units = part.Required(quantity);
                    var consumed = await ConsumeAsync(ingredient, units);
                    if (consumed.UncostedQuantity > 0)
                        throw new DomainException($"Completa el costo de {ingredient.Sku} antes de vender el plato.");
                    ingredientCost += decimal.Round(consumed.UnitCost * units, 2, MidpointRounding.AwayFromZero);
                }
                costSnapshot = new InventoryCostSnapshot(decimal.Round(ingredientCost / quantity, 4, MidpointRounding.AwayFromZero), 0);
                if (decimal.Round(costSnapshot.UnitCost * quantity, 2, MidpointRounding.AwayFromZero) != ingredientCost)
                    throw new DomainException("Divide la cantidad para conservar el costo exacto de la receta.");
            }
            else costSnapshot = await ConsumeAsync(product, quantity);
            var quoteLine = salesQuote?.Lines.SingleOrDefault(x => x.ProductId == product.Id);
            var pricing = await ResolveLinePricingAsync(db, product, quoteLine, selectedPriceList?.Id,
                tenant.DefaultTaxRate, taxProfilesById, cancellationToken);
            if (dining != null && (groupedLine.First().ExpectedUnitPrice != pricing.UnitPrice ||
                groupedLine.First().ExpectedTaxRate != pricing.TaxRate))
                throw new DomainException("Cambió un precio o impuesto. Revisa la comanda antes de cobrar.");
            if (parkedSale is not null)
            {
                var requestedLine = groupedLine.First();
                var intentLine = parkedSale.Lines.Single(x => x.ProductId == product.Id);
                if (requestedLine.ExpectedUnitPrice != pricing.UnitPrice || requestedLine.ExpectedTaxRate != pricing.TaxRate ||
                    requestedLine.ExpectedUnitPrice is null || requestedLine.ExpectedTaxRate is null ||
                    intentLine.UnitPriceSnapshot is null || intentLine.TaxRateSnapshot is null)
                    throw new ConcurrencyConflictException($"El precio o impuesto de {product.Sku} cambió después de revisar la venta (revisado {requestedLine.ExpectedUnitPrice}/{requestedLine.ExpectedTaxRate}; vigente {pricing.UnitPrice}/{pricing.TaxRate}). Actualiza el POS antes de cobrar.");
            }
            var manual = manualPrices?.GetValueOrDefault(product.Id);
            lines.Add(new SaleLine(product.Id, quoteLine?.Sku ?? product.Sku, quoteLine?.ProductName ?? product.DisplayName, manual?.UnitPrice ?? pricing.UnitPrice, quantity,
                pricing.TaxRate, costSnapshot.UnitCost, costSnapshot.UncostedQuantity, discounts[0], pricing.DgiiTaxIndicator,
                manual is null ? null : pricing.UnitPrice, manual?.Reason, manual?.CurrencyCode));
            if (recipeId != Guid.Empty) lines[^1].LinkRecipe(recipeId);
        }

        if (request.PaymentMethod == PaymentMethod.Credit && (customer is null || request.DueDate is null)) throw new DomainException("Selecciona un cliente y una fecha de vencimiento para vender a crédito.");
        if (request.PaymentMethod == PaymentMethod.Credit && request.DueDate < DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime))
            throw new DomainException("El vencimiento del crédito no puede ser anterior a hoy.");
        var sale = new Sale(tenantId, register.NextSaleNumber(), customer, request.PaymentMethod, lines, cashSession?.Id, cashierUserId, tenant.DefaultTaxRate, request.IdempotencyKey, registerCode, warehouseId, request.DueDate, salesQuote?.Id, parkedSale?.Id, selectedPriceList?.Id, selectedPriceList?.Name, origin);
        EnsureInvoiceReview(sale, origin, expectedPricingVersion);
        if (origin == SaleOrigin.AdministrativeInvoice) OJunnySyS.Application.Services.SalesInvoiceManualPriceRules.ValidateTotal(sale.Total);
        if (InitialCollectionKey(initialReceipt, initialReceipts) is { } collectionKey) sale.AssignInitialReceiptKey(collectionKey);
        if (fiscalNcf is not null) sale.AssignFiscalNcf(fiscalNcfType!, fiscalNcf);
        sale.AssignSeller(request.SellerUserId, sellerName);
        sale.RecordPayments(request.PaymentMethod == PaymentMethod.Credit ? [] : await ResolvePaymentAllocationsAsync(db, tenantId, register.Id, request, sale.Total, cancellationToken));
        if (parkedSale?.ProposedSplitJson is { } proposal)
        {
            var planned = System.Text.Json.JsonSerializer.Deserialize<ProposedTender[]>(proposal);
            if (planned is null || request.PaymentMethod != PaymentMethod.Other ||
                planned.Length != sale.Payments.Count || planned.Any(x => !sale.Payments.Any(
                    p => p.PaymentMethodId == x.PaymentMethodId && p.Amount == x.Amount)))
                throw new ConcurrencyConflictException("El reparto guardado cambió. Revisa la venta en espera antes de cobrar.");
        }
        else if (parkedSale is not null && sale.Payments.Count > 1)
        {
            var originalType = parkedSale.PaymentMethod switch
            {
                PaymentMethod.Cash => PaymentMethodType.Cash,
                PaymentMethod.Card => PaymentMethodType.Card,
                PaymentMethod.Transfer => PaymentMethodType.Transfer,
                PaymentMethod.Other => PaymentMethodType.Other,
                _ => throw new DomainException("No se puede dividir una venta a crédito.")
            };
            if (request.PaymentMethod != PaymentMethod.Other || !sale.Payments.Any(x => x.Type == originalType && x.Amount > 0))
                throw new DomainException("El pago dividido debe conservar el medio de la venta en espera.");
        }
        if (invoiceDraft is not null) invoiceDraft.MarkIssued(sale.Id, expectedDraftRevision!.Value);
        salesQuote?.MarkConverted(sale.Id);
        parkedSale?.Complete(sale.Id);
        if (dining != null) ApplyDiningPayment(dining, sale, cashierUserId);
        foreach (var movement in stockMovements)
            db.InventoryMovements.Add(new InventoryMovement(tenantId, movement.Product.Id, InventoryMovementType.Sale, -movement.Quantity, movement.WarehouseBalance, sale.Number, warehouseId, movement.Cost.UnitCost, movement.Quantity - movement.Cost.UncostedQuantity, decimal.Round(movement.Cost.UnitCost * (movement.Quantity - movement.Cost.UncostedQuantity), 2, MidpointRounding.AwayFromZero), sale.Id));
        if (sale.Total > 0m) customer?.RecordPurchase(sale.Total);
        db.Sales.Add(sale);
        await PostSaleJournalEntryAsync(db, tenantId, sale, cashierUserId, register.DefaultCostCenterId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var receipt in receipts.OrderBy(x => x.IdempotencyKey))
        {
            sale = await CustomerReceiptRecorder.RecordAsync(db, tenantId, sale.Id, cashierUserId, receipt, businessClock, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return sale;
    }

    private async Task PostSaleJournalEntryAsync(StoreDbContext db, Guid tenantId, Sale sale, Guid actorId, Guid? costCenterId, CancellationToken ct)
    {
        var costOfGoods = sale.Lines.Sum(x => x.CostTotal);
        if (sale.Total <= 0 && costOfGoods <= 0) return;

        var costCenter = costCenterId is { } id
            ? await db.CostCenters.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct)
                ?? throw new DomainException("El centro de costo del terminal ya no está disponible.")
            : null;

        var paymentAccountIds = sale.Payments.Select(x => x.LedgerAccountId).Distinct().ToArray();
        var codes = sale.Total <= 0 ? new[] { "1200", "5000" } : sale.PaymentMethod == PaymentMethod.Credit
            ? sale.TaxAmount > 0 ? new[] { "1200", "1100", "2100", "4000", "5000" } : new[] { "1200", "1100", "4000", "5000" }
            : sale.TaxAmount > 0 ? new[] { "1200", "2100", "4000", "5000" } : new[] { "1200", "4000", "5000" };
        var accounts = await db.ChartAccounts.Where(x => (codes.Contains(x.Code) || paymentAccountIds.Contains(x.Id)) && x.IsActive)
            .ToListAsync(ct);
        var accountsByCode = accounts.ToDictionary(x => x.Code);
        var accountsById = accounts.ToDictionary(x => x.Id);
        if (codes.Any(code => !accountsByCode.ContainsKey(code)) || paymentAccountIds.Any(id => !accountsById.ContainsKey(id)))
            throw new DomainException("Faltan las cuentas contables base para registrar la venta. Revisa el catálogo contable.");
        if (paymentAccountIds.Any(id => !accountsById[id].CanReceivePayments))
            throw new DomainException("Los medios de pago deben usar cuentas de caja, banco o saldo de pago.");

        var lines = sale.Total <= 0 ? new List<JournalEntryLine>() : sale.PaymentMethod == PaymentMethod.Credit
            ? new List<JournalEntryLine> { new(tenantId, accountsByCode["1100"].Id, accountsByCode["1100"].Code,
                accountsByCode["1100"].Name, sale.Total, 0, $"Cuenta por cobrar · {sale.CustomerName}", costCenter?.Id, costCenter?.Code, costCenter?.Name) }
            : sale.Payments.GroupBy(x => x.LedgerAccountId).Select(group =>
        {
            var account = accountsById[group.Key];
            return new JournalEntryLine(tenantId, account.Id, account.Code, account.Name,
                group.Sum(x => x.Amount), 0, $"Cobro de venta {sale.Number} · {string.Join(", ", group.Select(x => x.MethodName).Distinct())}",
                costCenter?.Id, costCenter?.Code, costCenter?.Name);
        }).ToList();
        if (sale.Subtotal > 0)
            lines.Add(new JournalEntryLine(tenantId, accountsByCode["4000"].Id, accountsByCode["4000"].Code,
                accountsByCode["4000"].Name, 0, sale.Subtotal, $"Venta {sale.Number}", costCenter?.Id, costCenter?.Code, costCenter?.Name));
        if (sale.TaxAmount > 0)
            lines.Add(new JournalEntryLine(tenantId, accountsByCode["2100"].Id, accountsByCode["2100"].Code,
                accountsByCode["2100"].Name, 0, sale.TaxAmount, $"Impuesto de venta {sale.Number}", costCenter?.Id, costCenter?.Code, costCenter?.Name));
        if (costOfGoods > 0)
        {
            lines.Add(new JournalEntryLine(tenantId, accountsByCode["5000"].Id, accountsByCode["5000"].Code,
                accountsByCode["5000"].Name, costOfGoods, 0, $"Costo de productos vendidos {sale.Number}", costCenter?.Id, costCenter?.Code, costCenter?.Name));
            lines.Add(new JournalEntryLine(tenantId, accountsByCode["1200"].Id, accountsByCode["1200"].Code,
                accountsByCode["1200"].Name, 0, costOfGoods, $"Salida de inventario {sale.Number}", costCenter?.Id, costCenter?.Code, costCenter?.Name));
        }

        var entryDate = DateOnly.FromDateTime(businessClock.ToBusinessTime(sale.CreatedAtUtc).DateTime);
        var number = $"AUTO-{entryDate:yyyyMMdd}-{sale.Id:N}"[..36];
        var entry = new JournalEntry(tenantId, number, entryDate,
            $"{(sale.Origin == SaleOrigin.AdministrativeInvoice ? "Factura administrativa" : "Venta POS")} {sale.Number}", actorId, lines, "SALE", sale.Id);
        db.JournalEntries.Add(entry);
    }

    private static async Task<Sale?> LoadSaleByCheckoutKeyAsync(StoreDbContext db, Guid tenantId, Guid idempotencyKey, CancellationToken ct) =>
        await db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND IdempotencyKey = {idempotencyKey} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).SingleOrDefaultAsync(ct);

    private static async Task<IReadOnlyList<PaymentAllocation>> ResolvePaymentAllocationsAsync(StoreDbContext db, Guid tenantId, Guid registerId,
        CheckoutRequest request, decimal total, CancellationToken ct)
    {
        Task<(Guid LedgerId, Guid? BankId, string? BankName)> DestinationAsync(TenantPaymentMethod method) =>
            PaymentDestinationResolver.ResolveAsync(db, tenantId, registerId, method, ct);

        if (request.Payments is null)
        {
            var kind = request.PaymentMethod switch
            {
                PaymentMethod.Cash => PaymentMethodType.Cash,
                PaymentMethod.Card => PaymentMethodType.Card,
                PaymentMethod.Transfer => PaymentMethodType.Transfer,
                PaymentMethod.Other => PaymentMethodType.Other,
                _ => throw new DomainException("El método de pago no es válido.")
            };
            var defaultCode = kind switch { PaymentMethodType.Cash => "cash", PaymentMethodType.Card => "card", PaymentMethodType.Transfer => "transfer", _ => "other" };
            var method = await db.TenantPaymentMethods.AsNoTracking().Where(x => x.IsActive && x.Type == kind)
                .OrderBy(x => x.Code == defaultCode ? 0 : 1).ThenBy(x => x.Name).FirstOrDefaultAsync(ct)
                ?? throw new DomainException("Ese medio de pago no está activo. Actualiza el POS y elige otra forma de pago.");
            var destination = await DestinationAsync(method);
            return [new PaymentAllocation(method.Id, method.Name, method.Type, total, destination.LedgerId, BankAccountId: destination.BankId, BankAccountName: destination.BankName)];
        }

        if (request.Payments.Count is < 1 or > 10) throw new DomainException("Selecciona entre uno y diez medios de pago.");
        if (request.Payments.Any(x => x.PaymentMethodId == Guid.Empty) || request.Payments.Select(x => x.PaymentMethodId).Distinct().Count() != request.Payments.Count)
            throw new DomainException("Cada medio de pago puede aparecer una sola vez.");
        var methods = new Dictionary<Guid, TenantPaymentMethod>();
        foreach (var payment in request.Payments.OrderBy(x => x.PaymentMethodId))
        {
            var method = await db.TenantPaymentMethods.AsNoTracking().SingleOrDefaultAsync(x => x.Id == payment.PaymentMethodId && x.IsActive, ct)
                ?? throw new DomainException("Uno de los medios de pago ya no está disponible. Actualiza el POS.");
            methods.Add(method.Id, method);
        }
        var allocations = new List<PaymentAllocation>();
        foreach (var payment in request.Payments)
        {
            var method = methods[payment.PaymentMethodId];
            var destination = await DestinationAsync(method);
            allocations.Add(new PaymentAllocation(method.Id, method.Name, method.Type, payment.Amount, destination.LedgerId, payment.Reference, destination.BankId, destination.BankName, payment.CashReceived));
        }
        return allocations;
    }

    private static async Task<string?> ResolveSellerNameAsync(StoreDbContext db, Guid tenantId, Guid? sellerUserId, CancellationToken ct)
    {
        return await PosSellerAuthorization.RequireActiveSellerNameAsync(db, tenantId, sellerUserId, ct);
    }

    private static void EnsureSameCheckout(Sale sale, CheckoutRequest request, Guid cashierUserId, string registerCode)
    {
        var requestedLines = request.Lines.GroupBy(x => x.ProductId).ToDictionary(x => x.Key,
            x => (Quantity: SumQuantities(x.Select(line => line.Quantity)), DiscountPercent: x.Select(line => line.DiscountPercent).Distinct().Single()));
        var storedLines = sale.Lines.ToDictionary(x => x.ProductId, x => (x.Quantity, x.DiscountPercent));
        if (sale.CashierUserId != cashierUserId || sale.CustomerId != request.CustomerId || sale.SellerUserId != request.SellerUserId || sale.ParkedSaleId != request.ParkedSaleId || sale.PaymentMethod != request.PaymentMethod
            || (request.PaymentMethod == PaymentMethod.Credit && sale.DueDate != request.DueDate) || sale.RegisterCode != registerCode || sale.PriceListId != request.PriceListId
            || !string.Equals(sale.FiscalNcfType, string.IsNullOrWhiteSpace(request.FiscalNcfType) ? null : request.FiscalNcfType.Trim().ToUpperInvariant(), StringComparison.Ordinal)
            || requestedLines.Count != storedLines.Count || requestedLines.Any(x => !storedLines.TryGetValue(x.Key, out var stored) || stored != x.Value))
            throw new DomainException("La clave de idempotencia ya se utilizó con otros datos de cobro.");
        if (request.Lines.Any(line =>
            line.ExpectedUnitPrice is { } price && sale.Lines.Single(stored => stored.ProductId == line.ProductId).UnitPrice != price ||
            line.ExpectedTaxRate is { } tax && sale.Lines.Single(stored => stored.ProductId == line.ProductId).TaxRate != tax))
            throw new DomainException("La clave de idempotencia ya se utilizó con otra revisión de precios.");
        if (request.Payments is not null)
        {
            var expected = request.Payments.ToDictionary(x => x.PaymentMethodId, x => (x.Amount, Reference: x.Reference?.Trim(), x.CashReceived));
            var actual = sale.Payments.ToDictionary(x => x.PaymentMethodId, x => (x.Amount, x.Reference, x.CashReceived));
            if (expected.Count != actual.Count || expected.Any(x => !actual.TryGetValue(x.Key, out var value) || value != x.Value))
                throw new DomainException("La clave de idempotencia ya se utilizó con otra distribución de pagos.");
        }
    }


    public async Task<SaleReceiptDto?> GetSaleReceiptAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var sale = await db.Sales.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts)
            .Include(x => x.Returns).ThenInclude(x => x.Lines).SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken);
        if (sale is null) return null;
        // Customer advances are external credits. They reduce the outstanding amount, never the invoice total.
        var balanceDue = sale.BalanceDue;
        if (balanceDue > 0m && sale.PaymentMethod == PaymentMethod.Credit)
        {
            var applied = await db.CustomerAdvanceApplications.AsNoTracking()
                .Where(x => x.TenantId == sale.TenantId && x.SaleId == sale.Id)
                .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
            balanceDue = Math.Max(0m, decimal.Round(balanceDue - applied, 2, MidpointRounding.AwayFromZero));
        }
        var registerCode = sale.RegisterCode;
        var register = await db.PosRegisters.AsNoTracking().SingleOrDefaultAsync(x => x.Code == registerCode, cancellationToken);
        var branch = register is null ? null : new ReceiptBranchPrintDetailsDto(register.ReceiptLegalName,
            register.ReceiptTaxIdentifier, register.ReceiptBusinessPhone, register.ReceiptBusinessAddress,
            register.ReceiptHeader, register.ReceiptFooter, register.ReceiptLayout is { HasOverrides: true } layout ? new PosReceiptLayoutDto(
                layout.PaperWidthMm, layout.Design, layout.CompactLineSpacing, layout.FontFamily, layout.FontSize,
                layout.MarginLeftMm, layout.MarginRightMm, layout.ShowCustomer, layout.ShowSku, layout.ShowTax,
                layout.ShowUnitPrice, layout.ShowLineTotals) : null);
        var receiptLines = sale.Lines.Select(x => new ReceiptLineDto(x.Id, x.Sku, x.ProductName, x.Quantity, x.UnitPrice, x.LineTotal,
            x.TaxRate, x.TaxAmount, x.DiscountPercent, x.DiscountAmount, x.CatalogUnitPrice, x.ManualPriceReason, x.ManualPriceCurrency)).ToArray();
        var unallocatedTax = sale.TaxAmount - receiptLines.Sum(x => x.TaxAmount);
        if (receiptLines.Length > 0 && unallocatedTax != 0)
            receiptLines[^1] = receiptLines[^1] with { TaxAmount = receiptLines[^1].TaxAmount + unallocatedTax };
        return new SaleReceiptDto(sale.Id, sale.Number, sale.CustomerName, sale.Subtotal, sale.TaxRate, sale.TaxAmount, sale.Total,
            sale.PaymentMethod, sale.Status, sale.CreatedAtUtc, registerCode,
            receiptLines,
            sale.Payments.Select(x => new SalePaymentDto(x.MethodName, x.Type, x.Amount, x.Reference, x.BankAccountName, x.CashReceived)).ToArray(), sale.SellerName,
            sale.Returns.OrderBy(x => x.CreatedAtUtc).Select(x => new SaleReturnDto(x.Id, x.Number, x.Subtotal, x.TaxAmount, x.Total,
                x.ReceivableCredit, x.RefundAmount, x.CreatedAtUtc, x.Lines.Select(line => new SaleReturnLineDto(line.SaleLineId, line.Sku,
                    line.ProductName, line.Quantity, line.UnitPrice, line.TaxRate, line.LineTotal, line.TaxAmount,
                    line.DiscountPercent, line.DiscountAmount, line.IsDamaged)).ToArray(), x.FiscalNcf, x.ModifiedFiscalNcf)).ToArray(), balanceDue, sale.DiscountAmount, sale.PriceListName, branch,
            sale.FiscalNcfType, sale.FiscalNcf, sale.Origin, sale.DueDate,
            sale.Receipts.OrderBy(x => x.CreatedAtUtc).Select(x => new CustomerReceiptHistoryDto(x.Number, x.MethodName, x.Amount, x.Reference, x.CreatedAtUtc)).ToArray());
    }

}
