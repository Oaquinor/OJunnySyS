using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfSupplierCreditNoteRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess,
    ILogger<EfSupplierCreditNoteRepository> logger) : ISupplierCreditNoteRepository
{
    public async Task<PagedResult<SupplierCreditNote>> GetPageAsync(string? search, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        await using var db = await OpenTenantContextAsync(cancellationToken);
        IQueryable<SupplierCreditNote> query = db.SupplierCreditNotes.AsNoTracking().AsSplitQuery().Include(x => x.Lines);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.CreditNoteNumber.Contains(term) || x.InvoiceNumber.Contains(term)
                || x.SupplierName.Contains(term) || x.PurchaseOrderNumber.Contains(term)
                || (x.Reference != null && x.Reference.Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        var size = Math.Clamp(pageSize, 1, 100);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var items = await query.OrderByDescending(x => x.IssuedOn).ThenByDescending(x => x.CreatedAtUtc)
            .Skip((currentPage - 1) * size).Take(size).ToListAsync(cancellationToken);
        return new PagedResult<SupplierCreditNote>(items, currentPage, size, total);
    }

    public async Task<IReadOnlyList<SupplierInvoiceReturnableLineDto>> GetReturnableLinesAsync(Guid supplierInvoiceId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await OpenTenantContextAsync(cancellationToken);
        var invoice = await db.SupplierInvoices.AsNoTracking()
            .Where(x => x.Id == supplierInvoiceId)
            .Select(x => new { x.Id, x.PurchaseOrderId })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La factura no existe en esta empresa.");
        var warehouseId = await db.PurchaseOrders.AsNoTracking().Where(x => x.Id == invoice.PurchaseOrderId)
            .Select(x => x.WarehouseId).SingleAsync(cancellationToken);
        var invoiceLines = await db.SupplierInvoiceLines.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .OrderBy(x => x.ProductName).Select(x => new { Line = x, Returned = db.SupplierCreditNoteLines.AsNoTracking()
                .Where(noteLine => noteLine.SupplierInvoiceLineId == x.Id).Sum(noteLine => (int?)noteLine.Quantity) ?? 0 })
            .ToListAsync(cancellationToken);
        var productIds = invoiceLines.Select(x => x.Line.ProductId).Distinct().ToArray();
        var stock = await db.WarehouseStocks.AsNoTracking().Where(x => x.WarehouseId == warehouseId && productIds.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, x => x.Quantity, cancellationToken);
        return invoiceLines.Select(x => new SupplierInvoiceReturnableLineDto(x.Line.Id, x.Line.ProductId, x.Line.Sku,
            x.Line.ProductName, x.Line.Quantity, x.Returned, Math.Max(0, x.Line.Quantity - x.Returned),
            stock.GetValueOrDefault(x.Line.ProductId), x.Line.UnitCost, x.Line.TaxRate)).ToArray();
    }

    public async Task<IReadOnlyList<SupplierCreditBalanceDto>> GetAvailableCreditsAsync(string? search,
        CancellationToken cancellationToken = default)
    {
        await using var db = await OpenTenantContextAsync(cancellationToken);
        var query = db.SupplierCreditNotes.AsNoTracking().Select(note => new
        {
            note.Id, note.CreditNoteNumber, note.SupplierId, note.SupplierName, note.InvoiceNumber, note.IssuedOn, OriginalAmount = note.Total,
            RemainingAmount = note.UnappliedAmount - (db.SupplierCreditApplications.AsNoTracking()
                .Where(application => application.SupplierCreditNoteId == note.Id)
                .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
        });
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.CreditNoteNumber.Contains(term) || x.SupplierName.Contains(term) || x.InvoiceNumber.Contains(term));
        }
        var rows = await query.Where(x => x.RemainingAmount > 0).OrderBy(x => x.IssuedOn).ThenBy(x => x.CreditNoteNumber)
            .Take(200).ToListAsync(cancellationToken);
        return rows.Select(x => new SupplierCreditBalanceDto(x.Id, x.CreditNoteNumber, x.SupplierId, x.SupplierName,
            x.InvoiceNumber, x.IssuedOn, x.OriginalAmount, x.RemainingAmount)).ToArray();
    }

    public async Task<IReadOnlyList<SupplierCreditInvoiceOptionDto>> GetOpenInvoicesForSupplierAsync(Guid supplierId,
        CancellationToken cancellationToken = default)
    {
        if (supplierId == Guid.Empty) throw new DomainException("Selecciona un proveedor válido.");
        await using var db = await OpenTenantContextAsync(cancellationToken);
        var rows = await db.SupplierInvoices.AsNoTracking().Where(invoice => invoice.SupplierId == supplierId)
            .Select(invoice => new
            {
                invoice.Id, invoice.InvoiceNumber, invoice.DueDate, invoice.Total,
                BalanceDue = invoice.Total
                - (db.SupplierPayments.AsNoTracking().Where(payment => payment.SupplierInvoiceId == invoice.Id)
                    .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m)
                - (db.SupplierCreditNotes.AsNoTracking().Where(note => note.SupplierInvoiceId == invoice.Id)
                    .Select(note => (decimal?)note.AppliedToInvoiceAmount).Sum() ?? 0m)
                - (db.SupplierCreditApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                    .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
            })
            .Where(x => x.BalanceDue > 0).OrderBy(x => x.DueDate).ThenBy(x => x.InvoiceNumber).Take(200).ToListAsync(cancellationToken);
        return rows.Select(x => new SupplierCreditInvoiceOptionDto(x.Id, x.InvoiceNumber, x.DueDate, x.Total, x.BalanceDue)).ToArray();
    }

    public async Task<IReadOnlyList<SupplierCreditApplicationHistoryDto>> GetRecentApplicationsAsync(int limit,
        CancellationToken cancellationToken = default)
    {
        await using var db = await OpenTenantContextAsync(cancellationToken);
        return await (from application in db.SupplierCreditApplications.AsNoTracking()
                      join note in db.SupplierCreditNotes.AsNoTracking()
                          on new { application.TenantId, Id = application.SupplierCreditNoteId } equals new { note.TenantId, note.Id }
                      join invoice in db.SupplierInvoices.AsNoTracking()
                          on new { application.TenantId, Id = application.SupplierInvoiceId } equals new { invoice.TenantId, invoice.Id }
                      orderby application.AppliedOn descending, application.CreatedAtUtc descending
                      select new SupplierCreditApplicationHistoryDto(application.Id, note.CreditNoteNumber, note.SupplierName,
                          invoice.InvoiceNumber, application.Amount, application.AppliedOn, application.ActorUserId, application.CreatedAtUtc))
            .Take(Math.Clamp(limit, 1, 100)).ToListAsync(cancellationToken);
    }

    public async Task<SupplierCreditNote> RegisterAsync(CreateSupplierCreditNoteRequest request, Guid actorId, DateOnly today,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario que registra la nota no coincide con la sesión autenticada.");
        if (request.IdempotencyKey == Guid.Empty || request.SupplierInvoiceId == Guid.Empty || string.IsNullOrWhiteSpace(request.CreditNoteNumber))
            throw new DomainException("Indica la factura, el número de nota y la clave de idempotencia.");
        if (request.Reference?.Trim().Length > 160) throw new DomainException("La referencia no puede superar 160 caracteres.");
        var requested = request.Lines?.ToArray() ?? throw new DomainException("Agrega las cantidades devueltas.");
        if (requested.Length is < 1 or > 200 || requested.Any(x => x.SupplierInvoiceLineId == Guid.Empty || x.Quantity is < 1 or > 100000)
            || requested.Select(x => x.SupplierInvoiceLineId).Distinct().Count() != requested.Length)
            throw new DomainException("Incluye entre 1 y 200 líneas únicas con cantidades válidas.");
        var sorted = requested.OrderBy(x => x.SupplierInvoiceLineId).ToArray();
        var fingerprint = string.Join("|", sorted.Select(x => $"{x.SupplierInvoiceLineId:N}:{x.Quantity}"));
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await OpenTenantContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var invoice = await db.SupplierInvoices.FromSqlInterpolated(
                $"SELECT * FROM SupplierInvoices WHERE TenantId = {tenantId} AND Id = {request.SupplierInvoiceId} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Lines).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La factura del proveedor no existe en esta empresa.");
        var duplicate = await db.SupplierCreditNotes.AsSplitQuery().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.SupplierInvoiceId != invoice.Id || duplicate.CreditNoteNumber != request.CreditNoteNumber.Trim()
                || duplicate.RequestFingerprint != fingerprint || duplicate.Reference != NormalizeReference(request.Reference))
                throw new DomainException("La clave de idempotencia ya corresponde a otra nota de crédito.");
            await transaction.CommitAsync(cancellationToken);
            return duplicate;
        }

        var order = await db.PurchaseOrders.FromSqlInterpolated(
                $"SELECT * FROM PurchaseOrders WHERE TenantId = {tenantId} AND Id = {invoice.PurchaseOrderId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La orden asociada a la factura no existe.");
        var alreadyCredited = await db.SupplierCreditNoteLines.AsNoTracking()
            .Where(x => x.SupplierInvoiceId == invoice.Id).GroupBy(x => x.SupplierInvoiceLineId)
            .Select(group => new { LineId = group.Key, Quantity = group.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.LineId, x => x.Quantity, cancellationToken);
        var requestedTotal = 0m;
        var noteLines = new List<SupplierCreditNoteLine>(requested.Length);
        var inventoryMovements = new List<InventoryMovement>();
        var inventoryValue = 0m;
        var taxValue = 0m;

        foreach (var item in sorted)
        {
            var invoiceLine = invoice.Lines.SingleOrDefault(x => x.Id == item.SupplierInvoiceLineId)
                ?? throw new DomainException("Una línea devuelta no pertenece a la factura seleccionada.");
            var available = invoiceLine.Quantity - alreadyCredited.GetValueOrDefault(invoiceLine.Id);
            if (item.Quantity > available)
                throw new DomainException($"La devolución supera las unidades disponibles de {invoiceLine.ProductName} ({Math.Max(0, available)}).");

            var product = await db.Products.FromSqlInterpolated(
                    $"SELECT * FROM Products WHERE TenantId = {tenantId} AND Id = {invoiceLine.ProductId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El producto devuelto ya no existe en esta empresa.");
            var warehouseStock = await db.WarehouseStocks.FromSqlInterpolated(
                    $"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {order.WarehouseId} AND ProductId = {product.Id} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("No existe el saldo del producto en el almacén de recepción.");
            if (warehouseStock.Quantity < item.Quantity)
                throw new DomainException($"No hay suficientes unidades de {invoiceLine.ProductName} en el almacén de origen para devolverlas al proveedor.");

            var creditedBefore = alreadyCredited.GetValueOrDefault(invoiceLine.Id);
            var taxBefore = decimal.Round(invoiceLine.UnitCost * creditedBefore * invoiceLine.TaxRate, 2, MidpointRounding.AwayFromZero);
            var taxAfter = decimal.Round(invoiceLine.UnitCost * (creditedBefore + item.Quantity) * invoiceLine.TaxRate, 2, MidpointRounding.AwayFromZero);
            var line = new SupplierCreditNoteLine(tenantId, invoice.Id, invoiceLine.Id, invoiceLine.PurchaseOrderLineId,
                product.Id, invoiceLine.Sku, invoiceLine.ProductName, item.Quantity, invoiceLine.UnitCost,
                invoiceLine.TaxRate, taxAfter - taxBefore);
            noteLines.Add(line);
            requestedTotal += line.LineTotal + line.TaxAmount;
            taxValue += line.TaxAmount;
            var cost = product.ConsumeInventory(item.Quantity);
            var valuationAmount = decimal.Round(cost.UnitCost * (item.Quantity - cost.UncostedQuantity), 2, MidpointRounding.AwayFromZero);
            inventoryValue += valuationAmount;
            warehouseStock.Adjust(-item.Quantity);
            inventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.SupplierReturn,
                -item.Quantity, warehouseStock.Quantity, $"Nota {request.CreditNoteNumber.Trim()}", order.WarehouseId, cost.UnitCost, item.Quantity - cost.UncostedQuantity, valuationAmount));
        }

        var payments = await db.SupplierPayments.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        var priorCredits = await db.SupplierCreditNotes.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.AppliedToInvoiceAmount).SumAsync(cancellationToken) ?? 0m;
        var priorApplications = await db.SupplierCreditApplications.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        requestedTotal = decimal.Round(requestedTotal, 2, MidpointRounding.AwayFromZero);
        var openBalance = Math.Max(0m, invoice.Total - payments - priorCredits - priorApplications);
        var appliedToInvoice = Math.Min(requestedTotal, openBalance);
        var unappliedAmount = requestedTotal - appliedToInvoice;

        var note = new SupplierCreditNote(tenantId, invoice.Id, order.Id, order.Number, invoice.SupplierId,
            invoice.SupplierName, invoice.InvoiceNumber, request.CreditNoteNumber, today, actorId,
            request.IdempotencyKey, fingerprint, request.Reference, appliedToInvoice, unappliedAmount, noteLines);
        foreach (var movement in inventoryMovements) movement.LinkSourceDocument(note.Id);
        db.InventoryMovements.AddRange(inventoryMovements);
        var requiredCodes = new List<string>();
        if (appliedToInvoice > 0m) requiredCodes.Add("2000");
        if (unappliedAmount > 0m) requiredCodes.Add("1210");
        if (inventoryValue > 0m) requiredCodes.Add("1200");
        if (taxValue > 0m) requiredCodes.Add("1300");
        var variance = decimal.Round(note.Total - inventoryValue - taxValue, 2, MidpointRounding.AwayFromZero);
        if (variance != 0m) requiredCodes.Add("5090");
        var accounts = await db.ChartAccounts.Where(x => requiredCodes.Contains(x.Code) && x.IsActive)
            .ToDictionaryAsync(x => x.Code, cancellationToken);
        if (requiredCodes.Any(code => !accounts.ContainsKey(code)))
            throw new DomainException("Activa las cuentas de CxP, crédito a favor, inventario, impuesto acreditable y diferencia de devolución antes de registrar la nota.");

        var entryLines = new List<JournalEntryLine>();
        if (appliedToInvoice > 0m)
            entryLines.Add(new JournalEntryLine(tenantId, accounts["2000"].Id, accounts["2000"].Code, accounts["2000"].Name,
                appliedToInvoice, 0, $"Nota de crédito {note.CreditNoteNumber} · {note.SupplierName}"));
        if (unappliedAmount > 0m)
            entryLines.Add(new JournalEntryLine(tenantId, accounts["1210"].Id, accounts["1210"].Code, accounts["1210"].Name,
                unappliedAmount, 0, $"Crédito a favor {note.CreditNoteNumber} · {note.SupplierName}"));
        if (inventoryValue > 0m)
            entryLines.Add(new JournalEntryLine(tenantId, accounts["1200"].Id, accounts["1200"].Code, accounts["1200"].Name,
                0, inventoryValue, $"Inventario devuelto · {note.CreditNoteNumber}"));
        if (taxValue > 0m)
            entryLines.Add(new JournalEntryLine(tenantId, accounts["1300"].Id, accounts["1300"].Code, accounts["1300"].Name,
                0, taxValue, $"Reversión impuesto acreditable · {note.CreditNoteNumber}"));
        if (variance > 0m)
            entryLines.Add(new JournalEntryLine(tenantId, accounts["5090"].Id, accounts["5090"].Code, accounts["5090"].Name,
                0, variance, $"Diferencia costo devolución · {note.CreditNoteNumber}"));
        else if (variance < 0m)
            entryLines.Add(new JournalEntryLine(tenantId, accounts["5090"].Id, accounts["5090"].Code, accounts["5090"].Name,
                Math.Abs(variance), 0, $"Diferencia costo devolución · {note.CreditNoteNumber}"));

        db.SupplierCreditNotes.Add(note);
        db.JournalEntries.Add(new JournalEntry(tenantId, $"NCP-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40],
            today, $"Devolución al proveedor {invoice.SupplierName} · Factura {invoice.InvoiceNumber}", actorId,
            entryLines, "SUPPLIERCREDITNOTE", note.Id));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo registrar la nota de crédito del proveedor {CreditNoteNumber} para la factura {SupplierInvoiceId}.",
                note.CreditNoteNumber, invoice.Id);
            throw new DomainException("No se pudo registrar la nota y su efecto en inventario y contabilidad; verifica su numeración.");
        }
        await transaction.CommitAsync(cancellationToken);
        return note;
    }

    public async Task<SupplierCreditApplication> ApplyCreditAsync(CreateSupplierCreditApplicationRequest request, Guid actorId,
        DateOnly today, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario que aplica el crédito no coincide con la sesión autenticada.");
        if (request.IdempotencyKey == Guid.Empty || request.SupplierCreditNoteId == Guid.Empty || request.SupplierInvoiceId == Guid.Empty
            || request.Amount <= 0m || request.Amount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("Indica la nota, la factura y un monto válido para aplicar.");

        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await OpenTenantContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var fingerprint = string.Join('|', request.SupplierCreditNoteId.ToString("N"), request.SupplierInvoiceId.ToString("N"),
            request.Amount.ToString("0.00", CultureInfo.InvariantCulture));
        var duplicate = await db.SupplierCreditApplications.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.SupplierCreditNoteId != request.SupplierCreditNoteId || duplicate.SupplierInvoiceId != request.SupplierInvoiceId
                || duplicate.Amount != request.Amount || duplicate.RequestFingerprint != fingerprint)
                throw new DomainException("La clave de aplicación ya corresponde a otro crédito.");
            await transaction.CommitAsync(cancellationToken);
            return duplicate;
        }

        var note = await db.SupplierCreditNotes.FromSqlInterpolated(
                $"SELECT * FROM SupplierCreditNotes WHERE TenantId = {tenantId} AND Id = {request.SupplierCreditNoteId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La nota de crédito no existe en esta empresa.");
        if (note.SupplierInvoiceId == request.SupplierInvoiceId)
            throw new DomainException("El crédito ya se aplicó automáticamente a su factura original.");
        var invoice = await db.SupplierInvoices.FromSqlInterpolated(
                $"SELECT * FROM SupplierInvoices WHERE TenantId = {tenantId} AND Id = {request.SupplierInvoiceId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La factura destino no existe en esta empresa.");
        if (invoice.SupplierId != note.SupplierId)
            throw new DomainException("El crédito y la factura deben pertenecer al mismo proveedor.");

        var usedCredit = await db.SupplierCreditApplications.AsNoTracking().Where(x => x.SupplierCreditNoteId == note.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        if (request.Amount > note.UnappliedAmount - usedCredit)
            throw new DomainException("El monto supera el saldo de crédito disponible en la nota.");
        var payments = await db.SupplierPayments.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        var invoiceCredits = await db.SupplierCreditNotes.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.AppliedToInvoiceAmount).SumAsync(cancellationToken) ?? 0m;
        var priorApplications = await db.SupplierCreditApplications.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        if (request.Amount > invoice.Total - payments - invoiceCredits - priorApplications)
            throw new DomainException("El crédito supera el saldo abierto de la factura destino.");

        var application = new SupplierCreditApplication(tenantId, note.Id, invoice.Id, note.SupplierId,
            request.Amount, today, actorId, request.IdempotencyKey, fingerprint);
        var accounts = await db.ChartAccounts.Where(x => (x.Code == "2000" || x.Code == "1210") && x.IsActive)
            .ToDictionaryAsync(x => x.Code, cancellationToken);
        if (accounts.Count != 2) throw new DomainException("Activa las cuentas de CxP y créditos a proveedores antes de aplicar el saldo a favor.");
        db.SupplierCreditApplications.Add(application);
        db.JournalEntries.Add(new JournalEntry(tenantId, $"APC-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40],
            today, $"Aplicación de crédito {note.CreditNoteNumber} a factura {invoice.InvoiceNumber}", actorId,
            [new JournalEntryLine(tenantId, accounts["2000"].Id, accounts["2000"].Code, accounts["2000"].Name,
                 request.Amount, 0, $"Aplicación de nota {note.CreditNoteNumber}"),
             new JournalEntryLine(tenantId, accounts["1210"].Id, accounts["1210"].Code, accounts["1210"].Name,
                 0, request.Amount, $"Aplicación a factura {invoice.InvoiceNumber}")],
            "SUPPLIERCREDITAPPLICATION", application.Id));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo aplicar el crédito {SupplierCreditNoteId} a la factura {SupplierInvoiceId}.", note.Id, invoice.Id);
            throw new DomainException("No se pudo aplicar el saldo a favor; verifica la clave y el saldo disponible.");
        }
        await transaction.CommitAsync(cancellationToken);
        return application;
    }

    private async Task<StoreDbContext> OpenTenantContextAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, ct);
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private static string? NormalizeReference(string? reference) => string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
}
