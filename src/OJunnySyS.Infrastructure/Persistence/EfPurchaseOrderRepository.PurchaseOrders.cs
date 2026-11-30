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

public sealed partial class EfPurchaseOrderRepository
{
    public async Task<PurchaseOrder> CreatePurchaseOrderAsync(CreatePurchaseOrderRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Lines.Count == 0) throw new DomainException("Agrega productos antes de guardar la compra.");
        if (request.Lines.Count > 200 || request.Lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0 || x.UnitCost < 0 || x.TaxRate is < 0 or > 1))
            throw new DomainException("La compra debe tener hasta 200 líneas con productos, cantidades, costos e impuestos válidos.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var supplier = await db.Suppliers.FromSqlInterpolated($"SELECT * FROM Suppliers WHERE Id = {request.SupplierId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El proveedor no existe o está inactivo.");
        var warehouseId = request.WarehouseId;
        if (warehouseId == Guid.Empty)
            warehouseId = await db.Warehouses.Where(x => x.Code == "MAIN" && x.IsActive).Select(x => x.Id).SingleOrDefaultAsync(cancellationToken);
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("Selecciona un almacén activo para recibir la compra.");
        var lines = new List<PurchaseOrderLine>();
        foreach (var grouped in request.Lines.GroupBy(x => new { x.ProductId, x.TaxRate }).OrderBy(x => x.Key.ProductId).ThenBy(x => x.Key.TaxRate))
        {
            var quantity = SumQuantities(grouped.Select(x => x.Quantity));
            if (quantity <= 0) throw new DomainException("La cantidad comprada debe ser mayor que cero.");
            var distinctCosts = grouped.Select(x => decimal.Round(x.UnitCost, 2)).Distinct().ToArray();
            if (distinctCosts.Length != 1) throw new DomainException("Las líneas repetidas del producto deben tener el mismo costo.");
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {grouped.Key.ProductId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("Uno de los productos ya no está disponible.");
            lines.Add(new PurchaseOrderLine(product.Id, product.Sku, product.DisplayName, quantity, distinctCosts[0], grouped.Key.TaxRate));
        }
        var number = $"C-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}";
        var order = new PurchaseOrder(tenantId, number, supplier, lines, request.Reference, request.DueDate, warehouseId);
        db.PurchaseOrders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return order;
    }

    public async Task<PurchaseOrder> ReceivePurchaseOrderAsync(Guid purchaseOrderId, Guid receivedByUserId, ReceivePurchaseOrderRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null || request.Lines is null) throw new DomainException("Indica las líneas de la recepción y su clave de idempotencia.");
        if (receivedByUserId == Guid.Empty) throw new DomainException("No se pudo identificar al usuario que registra la recepción.");
        if (request.IdempotencyKey == Guid.Empty) throw new DomainException("La clave de idempotencia de la recepción es obligatoria.");
        if (request.Lines.Count == 0) throw new DomainException("Indica al menos una línea recibida.");
        if (request.Lines.Count > 200 || request.Lines.Any(x => x.LineId == Guid.Empty || x.Quantity <= 0))
            throw new DomainException("La recepción debe incluir hasta 200 líneas con cantidades válidas.");
        var receiptLines = request.Lines.GroupBy(x => x.LineId).Select(x => new ReceivePurchaseLineRequest(x.Key, SumQuantities(x.Select(y => y.Quantity))))
            .OrderBy(x => x.LineId).ToArray();
        var requestFingerprint = string.Join("|", receiptLines.Select(x => $"{x.LineId:N}:{x.Quantity}"));
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var order = await db.PurchaseOrders
            .FromSqlInterpolated($"SELECT * FROM PurchaseOrders WHERE Id = {purchaseOrderId} AND TenantId = {tenantId} FOR UPDATE")
            .AsSplitQuery()
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La orden de compra no existe.");
        var existingBatch = await db.PurchaseReceiptBatches.SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (existingBatch is not null)
        {
            if (existingBatch.PurchaseOrderId != order.Id || !string.Equals(existingBatch.RequestFingerprint, requestFingerprint, StringComparison.Ordinal))
                throw new DomainException("La clave de idempotencia ya se usó para otra recepción.");
            return order;
        }
        var receivedLines = new List<(PurchaseOrderLine Line, int Quantity, decimal Tax)>();
        foreach (var receipt in receiptLines)
        {
            var line = order.Lines.SingleOrDefault(x => x.Id == receipt.LineId) ?? throw new DomainException("La línea no pertenece a esta compra.");
            var previouslyReceived = line.ReceivedQuantity;
            order.Receive(receipt.LineId, receipt.Quantity);
            var taxBefore = decimal.Round(line.UnitCost * previouslyReceived * line.TaxRate, 2, MidpointRounding.AwayFromZero);
            var taxAfter = decimal.Round(line.UnitCost * line.ReceivedQuantity * line.TaxRate, 2, MidpointRounding.AwayFromZero);
            receivedLines.Add((line, receipt.Quantity, taxAfter - taxBefore));
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {line.ProductId} AND TenantId = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("El producto de la orden ya no existe.");
            var warehouseStock = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {order.WarehouseId} AND ProductId = {product.Id} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("No existe el saldo del producto en el almacén de recepción.");
            product.ApplyPurchaseCost(receipt.Quantity, line.UnitCost);
            warehouseStock.Adjust(receipt.Quantity);
            product.AdjustStock(receipt.Quantity);
            db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.PurchaseReceipt, receipt.Quantity, warehouseStock.Quantity, order.Number, order.WarehouseId));
        }
        var batch = new PurchaseReceiptBatch(tenantId, order.Id, request.IdempotencyKey, requestFingerprint);
        db.PurchaseReceiptBatches.Add(batch);
        await PostPurchaseReceiptJournalEntryAsync(db, tenantId, order, batch.Id, receivedLines, receivedByUserId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return order;
    }

    private async Task PostPurchaseReceiptJournalEntryAsync(StoreDbContext db, Guid tenantId, PurchaseOrder order, Guid batchId,
        IReadOnlyCollection<(PurchaseOrderLine Line, int Quantity, decimal Tax)> receivedLines, Guid actorId, CancellationToken ct)
    {
        var subtotal = receivedLines.Sum(x => decimal.Round(x.Line.UnitCost * x.Quantity, 2, MidpointRounding.AwayFromZero));
        var tax = receivedLines.Sum(x => x.Tax);
        var total = subtotal + tax;
        if (total <= 0) return;
        var codes = tax > 0 ? new[] { "1200", "1300", "2200" } : new[] { "1200", "2200" };
        var accounts = await db.ChartAccounts.Where(x => codes.Contains(x.Code) && x.IsActive).ToDictionaryAsync(x => x.Code, ct);
        if (codes.Any(code => !accounts.ContainsKey(code)))
            throw new DomainException("Faltan las cuentas de inventario, impuesto acreditable o mercancía recibida pendiente de facturar.");
        var lines = new List<JournalEntryLine>
        {
            new(tenantId, accounts["1200"].Id, accounts["1200"].Code, accounts["1200"].Name, subtotal, 0, $"Inventario recibido · {order.Number}")
        };
        if (tax > 0) lines.Add(new JournalEntryLine(tenantId, accounts["1300"].Id, accounts["1300"].Code, accounts["1300"].Name, tax, 0, $"Impuesto acreditable · {order.Number}"));
        lines.Add(new JournalEntryLine(tenantId, accounts["2200"].Id, accounts["2200"].Code, accounts["2200"].Name, 0, total,
            $"Mercancía recibida pendiente de factura · {order.SupplierName}"));
        var entry = new JournalEntry(tenantId, $"REC-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40],
            DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), $"Recepción de compra {order.Number}", actorId, lines, "PURCHASERECEIPT", batchId);
        db.JournalEntries.Add(entry);
    }

    public async Task<PurchaseOrder> CancelPurchaseOrderAsync(Guid purchaseOrderId, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var order = await db.PurchaseOrders
            .FromSqlInterpolated($"SELECT * FROM PurchaseOrders WHERE Id = {purchaseOrderId} AND TenantId = {tenantId} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments)
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La orden de compra no existe.");
        order.Cancel();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return order;
    }
}
