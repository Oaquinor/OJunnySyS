using OJunnySyS.Application.Services;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfInventoryOperationsRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess,
    IBusinessClock businessClock) : IInventoryOperationsRepository
{
    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    public async Task<InventoryTransferResult> TransferInventoryAsync(InventoryTransferRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.IdempotencyKey == Guid.Empty) throw new DomainException("Indica una clave de operación válida para el traslado.");
        if (request.ProductId == Guid.Empty || request.SourceWarehouseId == Guid.Empty || request.DestinationWarehouseId == Guid.Empty || request.SourceWarehouseId == request.DestinationWarehouseId)
            throw new DomainException("Selecciona un producto y dos almacenes distintos.");
        if (request.Quantity <= 0) throw new DomainException("La cantidad a trasladar debe ser mayor que cero.");
        if (request.Reference?.Trim().Length > 100) throw new DomainException("La referencia del traslado no puede superar 100 caracteres.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var actorId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para registrar el traslado.");
        var requestedReference = request.Reference?.Trim() ?? string.Empty;
        var payload = string.Join('|', request.ProductId.ToString("N"), request.SourceWarehouseId.ToString("N"),
            request.DestinationWarehouseId.ToString("N"), request.Quantity.ToString("G29", CultureInfo.InvariantCulture), requestedReference);
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var prior = await db.InventoryTransfers.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (prior is not null)
        {
            if (!string.Equals(prior.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                throw new DomainException("La clave de operación ya se usó con otros datos de traslado.");
            await transaction.CommitAsync(cancellationToken);
            return new InventoryTransferResult(prior.Reference, prior.Quantity, prior.ProductId, prior.SourceWarehouseId,
                prior.SourceBalance, prior.DestinationWarehouseId, prior.DestinationBalance);
        }
        if (!await db.Users.AnyAsync(x => x.Id == actorId && x.TenantId == tenantId && (x.LockoutEnd == null || x.LockoutEnd <= businessClock.UtcNow), cancellationToken))
            throw new DomainException("El usuario del traslado no está activo en esta empresa.");
        var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {request.ProductId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El producto no existe o está inactivo.");
        var warehouseIds = new[] { request.SourceWarehouseId, request.DestinationWarehouseId }.Order().ToArray();
        foreach (var warehouseId in warehouseIds)
            if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
                throw new DomainException("Los dos almacenes deben existir y estar activos en esta empresa.");
        var stocks = new Dictionary<Guid, WarehouseStock>();
        foreach (var warehouseId in warehouseIds)
            stocks[warehouseId] = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {warehouseId} AND ProductId = {product.Id} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("No existe el saldo del producto en uno de los almacenes.");
        var source = stocks[request.SourceWarehouseId];
        var destination = stocks[request.DestinationWarehouseId];
        source.Adjust(-request.Quantity);
        destination.Adjust(request.Quantity);
        var reference = string.IsNullOrWhiteSpace(request.Reference) ? $"TR-{Guid.NewGuid():N}" : request.Reference.Trim();
        db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.TransferOut, -request.Quantity, source.Quantity, reference, request.SourceWarehouseId));
        db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.TransferIn, request.Quantity, destination.Quantity, reference, request.DestinationWarehouseId));
        db.InventoryTransfers.Add(new InventoryTransfer(tenantId, request.IdempotencyKey, fingerprint, actorId,
            product.Id, request.SourceWarehouseId, request.DestinationWarehouseId, request.Quantity,
            reference, source.Quantity, destination.Quantity));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InventoryTransferResult(reference, request.Quantity, product.Id, request.SourceWarehouseId, source.Quantity, request.DestinationWarehouseId, destination.Quantity);
    }

    public async Task<IReadOnlyList<InventoryAdjustmentDto>> GetInventoryAdjustmentsAsync(int count = 100, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.InventoryAdjustments.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 500))
            .Select(x => new InventoryAdjustmentDto(x.Id, x.Number, x.CreatedAtUtc, x.ProductId, x.ProductSku, x.ProductName,
                x.WarehouseId, x.WarehouseName, x.ActorUserId, x.ActorName, x.QuantityDelta, x.BalanceBefore, x.BalanceAfter,
                x.UnitCost, x.ValuationAmount, x.Reason, x.CounterAccountId, x.CounterAccountCode, x.CounterAccountName, x.JournalEntryNumber))
            .ToListAsync(cancellationToken);
    }

    public async Task<InventoryAdjustmentDto> AdjustInventoryAsync(InventoryAdjustmentRequest request, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.IdempotencyKey == Guid.Empty || request.ProductId == Guid.Empty || request.WarehouseId == Guid.Empty || request.CounterAccountId == Guid.Empty)
            throw new DomainException("Selecciona un producto, almacén, cuenta y clave de operación válidos.");
        InventoryQuantity.Validate(request.CountedQuantity ?? request.QuantityDelta);
        if (request.CountedQuantity is { } countedQuantity)
        {
            if (countedQuantity < 0 || request.QuantityDelta != 0 || request.UnitCost is not null)
                throw new DomainException("El conteo físico debe indicar una cantidad no negativa sin delta ni costo manual.");
        }
        else
        {
            if (request.QuantityDelta == 0 || request.QuantityDelta == int.MinValue)
                throw new DomainException("La cantidad del ajuste debe ser distinta de cero.");
            if (request.QuantityDelta > 0 && request.UnitCost is null or < 0 or > 9999999999.9999m)
                throw new DomainException("Indica un costo unitario válido para aumentar existencias.");
            if (request.QuantityDelta < 0 && request.UnitCost is not null)
                throw new DomainException("Al disminuir existencias se usa el costo promedio actual del producto.");
        }
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 3 or > 240)
            throw new DomainException("Explica el motivo del ajuste con entre 3 y 240 caracteres.");

        var tenantId = tenantContext.GetRequiredTenantId();
        var today = DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime);
        var reason = request.Reason.Trim();
        var adjustmentUnitCost = request.UnitCost is { } requestedUnitCost
            ? decimal.Round(requestedUnitCost, 4, MidpointRounding.AwayFromZero)
            : (decimal?)null;
        var fingerprintPayload = string.Join('|', request.ProductId.ToString("N"), request.WarehouseId.ToString("N"),
            request.CountedQuantity is { } requestedCount ? $"count:{requestedCount.ToString("G29", CultureInfo.InvariantCulture)}" : $"delta:{request.QuantityDelta.ToString("G29", CultureInfo.InvariantCulture)}",
            adjustmentUnitCost?.ToString("0.0000", CultureInfo.InvariantCulture) ?? "avg",
            request.CounterAccountId.ToString("N"), reason);
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintPayload)));

        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var prior = await db.InventoryAdjustments.SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (prior is not null)
        {
            if (!string.Equals(prior.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                throw new DomainException("La clave de operación ya se usó con otros datos de ajuste.");
            await transaction.CommitAsync(cancellationToken);
            return ToInventoryAdjustmentDto(prior);
        }

        var actor = await db.Users.FromSqlInterpolated($"SELECT * FROM AspNetUsers WHERE Id = {actorUserId} AND TenantId = {tenantId} AND (LockoutEnd IS NULL OR LockoutEnd <= UTC_TIMESTAMP()) FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El usuario que registra el ajuste no está activo en esta empresa.");
        var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {request.ProductId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El producto no existe o está inactivo en esta empresa.");
        var warehouse = await db.Warehouses.SingleOrDefaultAsync(x => x.Id == request.WarehouseId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El almacén no existe o está inactivo en esta empresa.");
        var stock = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {warehouse.Id} AND ProductId = {product.Id} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No hay un saldo inicializado para este producto y almacén.");
        var counterAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == request.CounterAccountId && x.IsActive, cancellationToken)
            ?? throw new DomainException("La cuenta de contrapartida no existe o está inactiva en esta empresa.");
        var balanceBefore = stock.Quantity;
        var quantityDelta = request.CountedQuantity is { } physicalCount ? physicalCount - balanceBefore : request.QuantityDelta;
        var isIncrease = quantityDelta > 0;
        if (quantityDelta == 0 && request.CountedQuantity is null)
            throw new DomainException("La cantidad del ajuste debe ser distinta de cero.");
        if (isIncrease && counterAccount.Type is not (AccountType.Revenue or AccountType.Equity))
            throw new DomainException("Un sobrante de inventario debe reconocerse contra una cuenta de ingreso u otro resultado.");
        if (quantityDelta < 0 && counterAccount.Type is not (AccountType.Expense or AccountType.Equity))
            throw new DomainException("Una pérdida de inventario debe reconocerse contra una cuenta de gasto u otro resultado.");

        var inventoryAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "1200" && x.IsActive && x.Type == AccountType.Asset, cancellationToken)
            ?? throw new DomainException("Activa la cuenta de inventario 1200 antes de contabilizar ajustes.");
        var uncostedRemoved = quantityDelta >= 0 ? 0 : Math.Min(product.UncostedQuantity, -quantityDelta);
        var costedQuantity = quantityDelta > 0 && (request.CountedQuantity is not null ? product.UnitCost > 0 : request.UnitCost.GetValueOrDefault() > 0)
            ? quantityDelta
            : quantityDelta < 0 ? -quantityDelta - uncostedRemoved : 0;
        var unitCost = request.CountedQuantity is not null || quantityDelta < 0 ? product.UnitCost : adjustmentUnitCost!.Value;
        var valuationAmount = decimal.Round(unitCost * costedQuantity, 2, MidpointRounding.AwayFromZero);
        if (valuationAmount > 999999999999.99m) throw new DomainException("La valoración del ajuste supera el límite contable permitido.");
        if (quantityDelta != 0)
        {
            product.ApplyInventoryAdjustment(quantityDelta,
                quantityDelta < 0 ? null : request.CountedQuantity is not null ? unitCost : adjustmentUnitCost);
            stock.Adjust(quantityDelta);
        }

        var numberPrefix = $"IA-{today:yyyyMMdd}-";
        var number = numberPrefix + $"{(await db.InventoryAdjustments.CountAsync(x => x.Number.StartsWith(numberPrefix), cancellationToken) + 1):0000}";
        string? journalEntryNumber = null;
        if (valuationAmount > 0m)
        {
            var nextEntry = await db.JournalEntries.CountAsync(x => x.EntryDate == today, cancellationToken) + 1;
            journalEntryNumber = $"JE-{today:yyyyMMdd}-{nextEntry:0000}";
        }
        var adjustment = new InventoryAdjustment(tenantId, number, request.IdempotencyKey, fingerprint,
            product.Id, product.Sku, product.DisplayName, warehouse.Id, warehouse.Name, actor.Id, actor.DisplayName,
            quantityDelta, balanceBefore, stock.Quantity, unitCost, valuationAmount, reason,
            counterAccount.Id, counterAccount.Code, counterAccount.Name, journalEntryNumber, request.CountedQuantity);
        db.InventoryAdjustments.Add(adjustment);
        if (quantityDelta != 0)
            db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.StockAdjustment,
                quantityDelta, stock.Quantity, number, warehouse.Id, unitCost, costedQuantity, valuationAmount, adjustment.Id));

        if (journalEntryNumber is not null)
        {
            var memo = $"{number} · {product.Sku} · {reason}";
            var inventoryDebit = isIncrease ? valuationAmount : 0m;
            var inventoryCredit = isIncrease ? 0m : valuationAmount;
            var counterDebit = isIncrease ? 0m : valuationAmount;
            var counterCredit = isIncrease ? valuationAmount : 0m;
            var lines = new[]
            {
                new JournalEntryLine(tenantId, inventoryAccount.Id, inventoryAccount.Code, inventoryAccount.Name, inventoryDebit, inventoryCredit, memo),
                new JournalEntryLine(tenantId, counterAccount.Id, counterAccount.Code, counterAccount.Name, counterDebit, counterCredit, memo)
            };
            db.JournalEntries.Add(new JournalEntry(tenantId, journalEntryNumber, today,
                $"Ajuste de inventario {number}", actor.Id, lines, "INVENTORYADJUSTMENT", adjustment.Id));
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToInventoryAdjustmentDto(adjustment);
    }

    private static InventoryAdjustmentDto ToInventoryAdjustmentDto(InventoryAdjustment x) => new(x.Id, x.Number, x.CreatedAtUtc,
        x.ProductId, x.ProductSku, x.ProductName, x.WarehouseId, x.WarehouseName, x.ActorUserId, x.ActorName,
        x.QuantityDelta, x.BalanceBefore, x.BalanceAfter, x.UnitCost, x.ValuationAmount, x.Reason,
        x.CounterAccountId, x.CounterAccountCode, x.CounterAccountName, x.JournalEntryNumber, x.CountedQuantity);

    private static IQueryable<InventoryKardexMovement> ProjectKardex(IQueryable<InventoryMovement> query) =>
        query.Select(x => new InventoryKardexMovement(x.Id, x.CreatedAtUtc, x.Type, x.QuantityDelta, x.BalanceAfter,
            x.Reference, x.UnitCostSnapshot, x.CostedQuantitySnapshot, x.ValuationAmountSnapshot, x.SourceDocumentId));

    private static async Task<decimal> BalanceAtCutoffAsync(
        IQueryable<InventoryMovement> ledger, DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        var before = ledger.Where(x => x.CreatedAtUtc < cutoff);
        var last = await before.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Take(2).Select(x => new { x.CreatedAtUtc, x.BalanceAfter }).ToListAsync(cancellationToken);
        if (last.Count == 0) return 0m;
        if (last.Count == 1 || last[0].CreatedAtUtc != last[1].CreatedAtUtc) return last[0].BalanceAfter;

        // A cycle ends at the preceding balance. Only query the latest group with a net change.
        var changedAt = await before.GroupBy(x => x.CreatedAtUtc)
            .Where(group => group.Sum(x => x.QuantityDelta) != 0m)
            .OrderByDescending(group => group.Key)
            .Select(group => (DateTimeOffset?)group.Key).FirstOrDefaultAsync(cancellationToken);
        var latestAt = last[0].CreatedAtUtc;
        var anchorAt = changedAt ?? latestAt;
        var groupRows = await ProjectKardex(before.Where(x => x.CreatedAtUtc == anchorAt || x.CreatedAtUtc == latestAt))
            .ToListAsync(cancellationToken);
        var balance = changedAt is null ? 0m : KardexChronology.ClosingOfChangingGroup(
            groupRows.Where(x => x.OccurredAtUtc == anchorAt).ToList());
        if (changedAt != latestAt)
            KardexChronology.Reconcile(groupRows.Where(x => x.OccurredAtUtc == latestAt).ToList(), balance);
        return balance;
    }

    public async Task<InventoryKardexPageData> GetKardexPageAsync(Guid productId, Guid warehouseId, DateOnly from, DateOnly to, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (from > to) throw new DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var (startUtc, endUtc) = businessClock.GetUtcRange(from, to);
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken);

        var product = await db.Products.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Id == productId)
            .Select(x => new { x.Sku, x.Name })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El producto no existe en la empresa activa.");
        var warehouseName = await db.Warehouses.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Id == warehouseId)
            .Select(x => x.Name)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El almacén no existe en la empresa activa.");

        var ledger = db.InventoryMovements.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ProductId == productId && x.WarehouseId == warehouseId);
        // The database can store several postings with the same timestamp. Last ID is not last balance.
        var opening = await BalanceAtCutoffAsync(ledger, startUtc, cancellationToken);
        var closing = await BalanceAtCutoffAsync(ledger, endUtc, cancellationToken);
        var inPeriod = ledger.Where(x => x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc);
        var totals = await inPeriod.GroupBy(_ => 1).Select(group => new
        {
            Count = group.Count(),
            Evidence = group.Count(x => x.ValuationAmountSnapshot != null),
            Quantity = group.Sum(x => Math.Abs(x.QuantityDelta)),
            Costed = group.Sum(x => x.CostedQuantitySnapshot ?? 0m),
            Incoming = group.Sum(x => x.QuantityDelta > 0 ? x.ValuationAmountSnapshot ?? 0m : 0m),
            Outgoing = group.Sum(x => x.QuantityDelta < 0 ? x.ValuationAmountSnapshot ?? 0m : 0m)
        }).SingleOrDefaultAsync(cancellationToken);
        var total = totals?.Count ?? 0;
        var size = Math.Clamp(pageSize, 1, 100);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        var resolvedPage = Math.Clamp(page, 1, pages);
        var skip = (resolvedPage - 1) * size;
        var bounds = await inPeriod.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Skip(skip).Take(size).Select(x => new { x.Id, x.CreatedAtUtc }).ToListAsync(cancellationToken);
        List<InventoryKardexMovement> entries = [];
        if (bounds.Count != 0)
        {
            // Include the complete first and last timestamp, even when they straddle the page limit.
            var first = bounds[0].CreatedAtUtc;
            var last = bounds[^1].CreatedAtUtc;
            var part = await ProjectKardex(inPeriod.Where(x => x.CreatedAtUtc >= first && x.CreatedAtUtc <= last)
                .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)).ToListAsync(cancellationToken);
            var offset = part.FindIndex(m => m.Id == bounds[0].Id);
            if (offset < 0) throw new DomainException("No se pudo identificar el inicio del detalle del Kardex.");
            var cursor = skip == 0 ? opening : await BalanceAtCutoffAsync(ledger, first, cancellationToken);
            foreach (var batch in part.GroupBy(m => m.OccurredAtUtc))
            {
                var ordered = KardexChronology.Reconcile(batch.ToList(), cursor);
                entries.AddRange(ordered);
                cursor = ordered[^1].BalanceAfter;
            }
            entries = entries.GetRange(offset, bounds.Count);
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryKardexPageData(productId, product.Sku, product.Name, warehouseId, warehouseName,
            from, to, opening, closing, entries, resolvedPage, size, total, totals?.Evidence ?? 0, totals?.Quantity ?? 0m, totals?.Costed ?? 0m, totals?.Incoming ?? 0m, totals?.Outgoing ?? 0m);
    }
}
