using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfSupplierInvoiceRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : ISupplierInvoiceRepository
{
    public async Task<PagedResult<SupplierInvoice>> GetPageAsync(string? search, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        {
            var invoices = Filter(db.SupplierInvoices.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Attachments), search);
            var total = await invoices.CountAsync(cancellationToken);
            var size = Math.Clamp(pageSize, 1, 100);
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
            var currentPage = Math.Clamp(page, 1, totalPages);
            var items = await invoices.OrderByDescending(x => x.IssuedOn).ThenByDescending(x => x.CreatedAtUtc)
                .Skip((currentPage - 1) * size).Take(size).ToListAsync(cancellationToken);
            return new PagedResult<SupplierInvoice>(items, currentPage, size, total);
        }
    }

    public async Task<IReadOnlyList<PurchaseOrderInvoiceableLineDto>> GetInvoiceableLinesAsync(Guid purchaseOrderId,
        CancellationToken cancellationToken = default)
    {
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        {
            var order = await db.PurchaseOrders.AsNoTracking().AsSplitQuery().Include(x => x.Lines)
                .SingleOrDefaultAsync(x => x.Id == purchaseOrderId, cancellationToken)
                ?? throw new DomainException("La orden no existe en esta empresa.");
            if (order.Status == PurchaseStatus.Cancelled) throw new DomainException("Una orden cancelada no admite facturas.");
            var lineIds = order.Lines.Select(x => x.Id).ToArray();
            var invoiced = await db.SupplierInvoiceLines.AsNoTracking().Where(x => lineIds.Contains(x.PurchaseOrderLineId))
                .GroupBy(x => x.PurchaseOrderLineId).Select(group => new { LineId = group.Key, Quantity = group.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => x.LineId, x => x.Quantity, cancellationToken);
            return order.Lines.Where(line => line.ReceivedQuantity > 0).Select(line =>
            {
                var invoicedQuantity = invoiced.GetValueOrDefault(line.Id);
                return new PurchaseOrderInvoiceableLineDto(line.Id, line.ProductId, line.Sku, line.ProductName,
                    line.ReceivedQuantity, invoicedQuantity, line.ReceivedQuantity - invoicedQuantity, line.UnitCost, line.TaxRate);
            }).ToArray();
        }
    }

    public async Task<SupplierInvoice> RegisterAsync(CreateSupplierInvoiceRequest request, Guid actorId, DateOnly today,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario que registra la factura no coincide con la sesión autenticada.");
        if (request.PurchaseOrderId == Guid.Empty || string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new DomainException("Indica la orden y el número de factura del proveedor.");
        if (request.IssuedOn > today) throw new DomainException("La fecha de emisión no puede ser futura.");
        var requested = request.Lines?.ToArray() ?? throw new DomainException("Agrega las cantidades facturadas.");
        if (requested.Length is < 1 or > 200 || requested.Any(x => x.PurchaseOrderLineId == Guid.Empty || x.Quantity is < 1 or > 100000)
            || requested.Select(x => x.PurchaseOrderLineId).Distinct().Count() != requested.Length)
            throw new DomainException("Incluye entre 1 y 200 líneas únicas con cantidades válidas.");

        var tenantId = tenantContext.GetRequiredTenantId();
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var order = await db.PurchaseOrders
                .FromSqlInterpolated($"SELECT * FROM PurchaseOrders WHERE Id = {request.PurchaseOrderId} AND TenantId = {tenantId} FOR UPDATE")
                .AsSplitQuery().Include(x => x.Lines).SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("La orden no existe en esta empresa.");
            if (order.Status == PurchaseStatus.Cancelled) throw new DomainException("Una orden cancelada no admite facturas.");

            var supplier = await db.Suppliers.FromSqlInterpolated($"SELECT * FROM Suppliers WHERE Id = {order.SupplierId} AND TenantId = {tenantId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El proveedor de la orden ya no existe.");
            var invoiceNumber = request.InvoiceNumber.Trim();
            var existing = await db.SupplierInvoices.AsSplitQuery().Include(x => x.Lines).Include(x => x.Attachments)
                .SingleOrDefaultAsync(x => x.SupplierId == supplier.Id && x.InvoiceNumber == invoiceNumber, cancellationToken);
            if (existing is not null)
            {
                EnsureSameInvoice(existing, order, request);
                if (request.Attachment is { } existingAttachment)
                {
                    var knownAttachment = existing.Attachments.FirstOrDefault(x =>
                        x.Sha256 == SupplierInvoiceAttachment.ComputeSha256(existingAttachment.Content));
                    if (knownAttachment is null)
                    {
                        var added = existing.AddAttachment(actorId, existingAttachment.FileName,
                            existingAttachment.ContentType, existingAttachment.Content);
                        // El documento existe y el dominio ya generó el Id. Registrar el adjunto como nuevo.
                        db.SupplierInvoiceAttachments.Add(added);
                        db.SupplierInvoiceAttachmentContents.Add(new SupplierInvoiceAttachmentContent(tenantId,
                            added.Id, existingAttachment.Content));
                        await db.SaveChangesAsync(cancellationToken);
                    }
                }
                await transaction.CommitAsync(cancellationToken);
                return existing;
            }

            var lineIds = requested.Select(x => x.PurchaseOrderLineId).ToArray();
            var invoicedTotals = await db.SupplierInvoiceLines.AsNoTracking()
                .Where(x => lineIds.Contains(x.PurchaseOrderLineId))
                .GroupBy(x => x.PurchaseOrderLineId)
                .Select(group => new { LineId = group.Key, Quantity = group.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => x.LineId, x => x.Quantity, cancellationToken);
            var invoiceLines = new List<SupplierInvoiceLine>(requested.Length);
            foreach (var item in requested)
            {
                var orderLine = order.Lines.SingleOrDefault(x => x.Id == item.PurchaseOrderLineId)
                    ?? throw new DomainException("Una línea facturada no pertenece a la orden seleccionada.");
                var invoicedQuantity = invoicedTotals.GetValueOrDefault(orderLine.Id);
                var available = orderLine.ReceivedQuantity - invoicedQuantity;
                if (orderLine.ReceivedQuantity == 0)
                    throw new DomainException($"{orderLine.ProductName} todavía no tiene unidades recibidas.");
                if (item.Quantity > available)
                    throw new DomainException($"La factura supera las unidades recibidas pendientes de facturar de {orderLine.ProductName} ({available}).");

                var taxBefore = decimal.Round(orderLine.UnitCost * invoicedQuantity * orderLine.TaxRate, 2, MidpointRounding.AwayFromZero);
                var taxAfter = decimal.Round(orderLine.UnitCost * (invoicedQuantity + item.Quantity) * orderLine.TaxRate, 2, MidpointRounding.AwayFromZero);

                // The cumulative tax delta keeps partial invoices aligned with the tax already accrued on each receipt.
                invoiceLines.Add(new SupplierInvoiceLine(tenantId, orderLine.Id, orderLine.ProductId, orderLine.Sku,
                    orderLine.ProductName, item.Quantity, orderLine.UnitCost, orderLine.TaxRate, taxAfter - taxBefore));
            }

            var invoice = new SupplierInvoice(tenantId, order.Id, order.Number, supplier.Id, supplier.Name, invoiceNumber,
                request.IssuedOn, request.DueDate, actorId, request.Reference, invoiceLines);
            if (request.Attachment is { } attachment)
            {
                var added = invoice.AddAttachment(actorId, attachment.FileName, attachment.ContentType, attachment.Content);
                db.SupplierInvoiceAttachmentContents.Add(new SupplierInvoiceAttachmentContent(tenantId, added.Id, attachment.Content));
            }
            var payableAccounts = await db.ChartAccounts.Where(x => (x.Code == "2000" || x.Code == "2200") && x.IsActive)
                .ToDictionaryAsync(x => x.Code, cancellationToken);
            if (!payableAccounts.TryGetValue("2000", out var accountsPayable)
                || !payableAccounts.TryGetValue("2200", out var goodsReceivedNotInvoiced))
                throw new DomainException("Activa las cuentas de cuentas por pagar y mercancía recibida pendiente de factura antes de registrar facturas de proveedor.");

            db.SupplierInvoices.Add(invoice);
            var reclassification = new JournalEntry(tenantId,
                $"FPR-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40], today,
                $"Factura de proveedor {invoice.InvoiceNumber} · Orden {order.Number}", actorId,
                [new JournalEntryLine(tenantId, goodsReceivedNotInvoiced.Id, goodsReceivedNotInvoiced.Code,
                        goodsReceivedNotInvoiced.Name, invoice.Total, 0, $"Aplicación GRNI · {invoice.InvoiceNumber}"),
                 new JournalEntryLine(tenantId, accountsPayable.Id, accountsPayable.Code,
                        accountsPayable.Name, 0, invoice.Total, $"Obligación proveedor · {invoice.InvoiceNumber}")],
                "SUPPLIERINVOICE", invoice.Id);
            db.JournalEntries.Add(reclassification);
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException)
            {
                throw new DomainException("No se pudo registrar la factura y su reclasificación contable; verifica la numeración y las cuentas configuradas.");
            }
            await transaction.CommitAsync(cancellationToken);
            return invoice;
        }
    }

    public async Task<SupplierInvoiceAttachment> AddAttachmentAsync(Guid supplierInvoiceId,
        CreateSupplierInvoiceAttachmentRequest request, Guid actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario responsable no coincide con la sesión autenticada.");
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var tenantId = tenantContext.GetRequiredTenantId();
            var invoice = await db.SupplierInvoices.FromSqlInterpolated(
                    $"SELECT * FROM SupplierInvoices WHERE TenantId = {tenantId} AND Id = {supplierInvoiceId} FOR UPDATE")
                .IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == supplierInvoiceId, cancellationToken)
                ?? throw new DomainException("La factura no existe en esta empresa.");
            await db.Entry(invoice).Collection(nameof(SupplierInvoice.Attachments)).LoadAsync(cancellationToken);
            var hash = SupplierInvoiceAttachment.ComputeSha256(request.Content);
            var attachment = invoice.Attachments.FirstOrDefault(x => x.Sha256 == hash);
            if (attachment is null)
            {
                attachment = invoice.AddAttachment(actorId, request.FileName, request.ContentType, request.Content);
                // El documento existe y el dominio ya generó el Id. Registrar el adjunto como nuevo.
                db.SupplierInvoiceAttachments.Add(attachment);
                db.SupplierInvoiceAttachmentContents.Add(new SupplierInvoiceAttachmentContent(tenantId, attachment.Id, request.Content));
                await db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return attachment;
        }
    }

    public async Task<SupplierInvoiceAttachmentFileDto> GetAttachmentAsync(Guid supplierInvoiceId, Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        var db = await OpenTenantContextAsync(cancellationToken);
        await using (db)
        {
            var attachment = await db.SupplierInvoiceAttachments.AsNoTracking().SingleOrDefaultAsync(
                x => x.SupplierInvoiceId == supplierInvoiceId && x.Id == attachmentId, cancellationToken)
                ?? throw new DomainException("El comprobante no existe en esta empresa o factura.");
            var payload = await db.SupplierInvoiceAttachmentContents.AsNoTracking().SingleOrDefaultAsync(
                x => x.AttachmentId == attachment.Id, cancellationToken)
                ?? throw new DomainException("El contenido del comprobante no está disponible.");
            return new SupplierInvoiceAttachmentFileDto(attachment.FileName, attachment.ContentType, payload.CopyContent());
        }
    }

    private static IQueryable<SupplierInvoice> Filter(IQueryable<SupplierInvoice> invoices, string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return invoices;
        var term = search.Trim();
        return invoices.Where(x => x.InvoiceNumber.Contains(term) || x.PurchaseOrderNumber.Contains(term) || x.SupplierName.Contains(term)
            || (x.Reference != null && x.Reference.Contains(term)));
    }

    private static void EnsureSameInvoice(SupplierInvoice existing, PurchaseOrder order, CreateSupplierInvoiceRequest request)
    {
        var requested = request.Lines.OrderBy(x => x.PurchaseOrderLineId).ToArray();
        var previous = existing.Lines.OrderBy(x => x.PurchaseOrderLineId).ToArray();
        if (existing.PurchaseOrderId != order.Id || existing.IssuedOn != request.IssuedOn || existing.DueDate != request.DueDate
            || existing.Reference != (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim())
            || previous.Length != requested.Length
            || previous.Where((line, index) => line.PurchaseOrderLineId != requested[index].PurchaseOrderLineId || line.Quantity != requested[index].Quantity).Any())
            throw new DomainException("El número de factura del proveedor ya está registrado con otros datos.");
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
}
