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

public sealed partial class EfStoreRepository
{
    public async Task<IReadOnlyList<Supplier>> SearchSuppliersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var suppliers = db.Suppliers.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query)) suppliers = suppliers.Where(x => x.Name.Contains(query) || x.Email.Contains(query) || (x.TaxIdentifier != null && x.TaxIdentifier.Contains(query)));
        return await suppliers.OrderBy(x => x.Name).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Supplier>> GetSuppliersPageAsync(string? query, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var suppliers = FilterSuppliers(db.Suppliers.AsNoTracking(), query, includeInactive);
        var size = Math.Clamp(pageSize, 1, 100);
        return await suppliers.OrderBy(x => x.Name).ThenBy(x => x.Id).Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<int> CountSuppliersAsync(string? query, bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await FilterSuppliers(db.Suppliers.AsNoTracking(), query, includeInactive).CountAsync(cancellationToken);
    }

    public async Task<SupplierCatalogSummaryDto> GetSupplierCatalogSummaryAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var suppliers = db.Suppliers.AsNoTracking();
        var active = await suppliers.CountAsync(x => x.IsActive, cancellationToken);
        var inactive = await suppliers.CountAsync(x => !x.IsActive, cancellationToken);
        return new SupplierCatalogSummaryDto(active, inactive);
    }

    private static IQueryable<Supplier> FilterSuppliers(IQueryable<Supplier> suppliers, string? query, bool includeInactive)
    {
        if (!includeInactive) suppliers = suppliers.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            suppliers = suppliers.Where(x => x.Name.Contains(term) || x.Email.Contains(term) || (x.TaxIdentifier != null && x.TaxIdentifier.Contains(term)) || x.Phone.Contains(term));
        }
        return suppliers;
    }

    public async Task<Supplier> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var supplier = new Supplier(tenantId, request.Name, request.TaxIdentifier, request.Email, request.Phone, request.Notes);
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (supplier.TaxIdentifier is not null && await db.Suppliers.AnyAsync(x => x.TaxIdentifier == supplier.TaxIdentifier, cancellationToken))
            throw new DomainException("Ya existe un proveedor con ese identificador fiscal.");
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(cancellationToken);
        return supplier;
    }

    public async Task<Supplier> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El proveedor no existe o está inactivo.");
        if (supplier.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo.");
        supplier.UpdateContact(request.Name, request.TaxIdentifier, request.Email, request.Phone, request.Notes);
        if (supplier.TaxIdentifier is not null && await db.Suppliers.AnyAsync(x => x.Id != supplierId && x.TaxIdentifier == supplier.TaxIdentifier, cancellationToken))
            throw new DomainException("Ya existe un proveedor con ese identificador fiscal.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo."); }
        return supplier;
    }

    public async Task<Supplier> DeactivateSupplierAsync(Guid supplierId, long expectedRevision, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El proveedor no existe o ya está inactivo.");
        if (supplier.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo.");
        supplier.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo."); }
        return supplier;
    }

    public async Task<Supplier> SetSupplierActiveAsync(Guid supplierId, SetSupplierActiveRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken)
            ?? throw new DomainException("El proveedor no existe en la empresa activa.");
        if (supplier.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo.");
        if (request.IsActive) supplier.Activate(); else supplier.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo."); }
        return supplier;
    }

    public async Task<PurchaseOrderPageData> GetPurchaseOrdersPageAsync(string? search, PurchaseStatus? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var orders = db.PurchaseOrders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            orders = orders.Where(order => order.Number.Contains(term) || order.SupplierName.Contains(term)
                || (order.Reference != null && order.Reference.Contains(term)));
        }
        if (status is not null) orders = orders.Where(order => order.Status == status.Value);

        var totalItems = await orders.CountAsync(cancellationToken);
        var summary = await orders.Select(order => new
        {
            order.Status,
            PendingUnits = order.Status == PurchaseStatus.Draft || order.Status == PurchaseStatus.PartiallyReceived
                ? order.Lines.Sum(line => line.Quantity - line.ReceivedQuantity) : 0,
            ReceivedAmount = db.PurchaseOrderLines.Where(line => line.PurchaseOrderId == order.Id)
                .Select(line => (decimal?)(Math.Round(line.UnitCost * line.ReceivedQuantity, 2)
                    + Math.Round(Math.Round(line.UnitCost * line.ReceivedQuantity, 2) * line.TaxRate, 2)))
                .Sum() ?? 0m,
            AmountPaid = db.SupplierPayments.Where(payment => payment.PurchaseOrderId == order.Id)
                .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m
        })
        .Select(item => new
        {
            item.Status,
            item.PendingUnits,
            Balance = item.Status == PurchaseStatus.Cancelled ? 0m : item.ReceivedAmount - item.AmountPaid
        }).GroupBy(_ => 1).Select(group => new
        {
            OpenOrders = group.Count(item => item.Status == PurchaseStatus.Draft || item.Status == PurchaseStatus.PartiallyReceived),
            PendingUnits = group.Sum(item => item.PendingUnits),
            OutstandingBalance = group.Sum(item => item.Balance)
        }).SingleOrDefaultAsync(cancellationToken);

        var size = Math.Clamp(pageSize, 1, 100);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)size));
        var resolvedPage = Math.Clamp(page, 1, totalPages);
        var items = await orders.AsSplitQuery().Include(order => order.Lines).Include(order => order.Payments)
            .OrderByDescending(order => order.CreatedAtUtc).ThenByDescending(order => order.Id)
            .Skip((resolvedPage - 1) * size).Take(size).ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PurchaseOrderPageData(items, totalItems, resolvedPage, size, summary?.OpenOrders ?? 0,
            summary?.PendingUnits ?? 0m, summary?.OutstandingBalance ?? 0m);
    }

    public async Task<PayablesAgingPageData> GetOpenPayablesPageAsync(DateOnly asOfDate, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var thirtyDaysAgo = asOfDate.AddDays(-30);
        var sixtyDaysAgo = asOfDate.AddDays(-60);
        var ninetyDaysAgo = asOfDate.AddDays(-90);
        var invoiceBalances = db.SupplierInvoices.AsNoTracking().Select(invoice => new
        {
            Invoice = invoice,
            AmountPaid = db.SupplierPayments.AsNoTracking()
                .Where(payment => payment.SupplierInvoiceId == invoice.Id)
                .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m
        });
        var groupedBands = await invoiceBalances
            .Where(item => item.Invoice.Total - item.AmountPaid > 0)
            .Select(item => new { item.Invoice.DueDate, BalanceDue = item.Invoice.Total - item.AmountPaid })
            .GroupBy(item => item.DueDate == null ? PayableAgingBucket.NoDueDate
                : item.DueDate >= asOfDate ? PayableAgingBucket.Current
                : item.DueDate >= thirtyDaysAgo ? PayableAgingBucket.Days1To30
                : item.DueDate >= sixtyDaysAgo ? PayableAgingBucket.Days31To60
                : item.DueDate >= ninetyDaysAgo ? PayableAgingBucket.Days61To90
                : PayableAgingBucket.Over90Days)
            .Select(group => new { Bucket = group.Key, Count = group.Count(), Balance = group.Sum(item => item.BalanceDue) })
            .ToListAsync(cancellationToken);
        var grniAmounts = db.PurchaseOrders.AsNoTracking()
            .Where(order => order.Status != PurchaseStatus.Cancelled)
            .Select(order => new
            {
                ReceivedAmount = db.PurchaseOrderLines.AsNoTracking()
                    .Where(line => line.PurchaseOrderId == order.Id)
                    .Select(line => (decimal?)(Math.Round(line.UnitCost * line.ReceivedQuantity, 2)
                        + Math.Round(Math.Round(line.UnitCost * line.ReceivedQuantity, 2) * line.TaxRate, 2)))
                    .Sum() ?? 0m,
                Invoiced = db.SupplierInvoices.AsNoTracking()
                    .Where(invoice => invoice.PurchaseOrderId == order.Id)
                    .Select(invoice => (decimal?)invoice.Total).Sum() ?? 0m
            })
            .Select(item => item.ReceivedAmount - item.Invoiced)
            .Where(balance => balance > 0);
        var grniCount = await grniAmounts.CountAsync(cancellationToken);
        var grniBalance = await grniAmounts.Select(balance => (decimal?)balance).SumAsync(cancellationToken) ?? 0m;
        var byBucket = groupedBands.ToDictionary(x => x.Bucket, x => new PayableAgingBand(x.Bucket, x.Count, x.Balance));
        var completeBands = Enum.GetValues<PayableAgingBucket>()
            .Select(bucket => byBucket.GetValueOrDefault(bucket) ?? new PayableAgingBand(bucket, 0, 0m))
            .ToArray();
        var summary = new PayablesAgingSummary(completeBands.Sum(x => x.Count), completeBands.Sum(x => x.Balance), completeBands,
            grniCount, grniBalance);
        var size = Math.Clamp(pageSize, 1, 100);
        var totalPages = Math.Max(1, (int)Math.Ceiling(summary.OpenItems / (double)size));
        var resolvedPage = Math.Clamp(page, 1, totalPages);
        var items = await db.SupplierInvoices.AsNoTracking()
            .Select(invoice => new
            {
                Invoice = invoice,
                AmountPaid = db.SupplierPayments.AsNoTracking()
                    .Where(payment => payment.SupplierInvoiceId == invoice.Id)
                    .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m
            })
            .Where(item => item.Invoice.Total - item.AmountPaid > 0)
            .OrderBy(item => item.Invoice.DueDate)
            .ThenBy(item => item.Invoice.PurchaseOrderId)
            .ThenBy(item => item.Invoice.Id)
            .Skip((resolvedPage - 1) * size)
            .Take(size)
            .Select(item => new PayableBalanceDto(item.Invoice.PurchaseOrderId, item.Invoice.PurchaseOrderNumber,
                item.Invoice.SupplierName, item.Invoice.Reference, item.Invoice.DueDate, item.Invoice.Total,
                item.AmountPaid, item.Invoice.Total - item.AmountPaid, item.Invoice.Id, item.Invoice.InvoiceNumber))
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PayablesAgingPageData(summary, items, resolvedPage, size);
    }

    internal static IQueryable<PayableBalanceDto> QueryOpenPayables(StoreDbContext db)
    {
        var invoices = db.SupplierInvoices.AsNoTracking()
            .Select(invoice => new
            {
                Invoice = invoice,
                AmountPaid = db.SupplierPayments.AsNoTracking()
                    .Where(payment => payment.SupplierInvoiceId == invoice.Id)
                    .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m
            })
            .Where(item => item.Invoice.Total - item.AmountPaid > 0)
            .Select(item => new
            {
                item.Invoice.PurchaseOrderId,
                Number = item.Invoice.PurchaseOrderNumber,
                item.Invoice.SupplierName, item.Invoice.Reference, item.Invoice.DueDate, item.Invoice.Total,
                item.AmountPaid,
                BalanceDue = item.Invoice.Total - item.AmountPaid,
                SupplierInvoiceId = (Guid?)item.Invoice.Id,
                InvoiceNumber = (string?)item.Invoice.InvoiceNumber
            });

        return invoices.Select(item => new PayableBalanceDto(item.PurchaseOrderId, item.Number,
            item.SupplierName, item.Reference, item.DueDate, item.Total, item.AmountPaid, item.BalanceDue,
            item.SupplierInvoiceId, item.InvoiceNumber));
    }

    internal static IQueryable<GoodsReceivedNotInvoicedDto> QueryOpenGrni(StoreDbContext db)
    {
        return db.PurchaseOrders.AsNoTracking()
            .Where(order => order.Status != PurchaseStatus.Cancelled)
            .Select(order => new
            {
                Order = order,
                ReceivedAmount = db.PurchaseOrderLines.AsNoTracking()
                    .Where(line => line.PurchaseOrderId == order.Id)
                    .Select(line => (decimal?)(Math.Round(line.UnitCost * line.ReceivedQuantity, 2)
                        + Math.Round(Math.Round(line.UnitCost * line.ReceivedQuantity, 2) * line.TaxRate, 2)))
                    .Sum() ?? 0m,
                Invoiced = db.SupplierInvoices.AsNoTracking()
                    .Where(invoice => invoice.PurchaseOrderId == order.Id)
                    .Select(invoice => (decimal?)invoice.Total).Sum() ?? 0m,
            })
            .Where(item => item.ReceivedAmount - item.Invoiced > 0)
            .Select(item => new GoodsReceivedNotInvoicedDto(item.Order.Id, item.Order.Number, item.Order.SupplierName,
                item.ReceivedAmount - item.Invoiced));
    }

    public async Task<Sale> RecordCustomerReceiptAsync(Guid saleId, Guid actorId, CustomerReceiptRequest request, CancellationToken cancellationToken = default)
    {
        if (request.IdempotencyKey == Guid.Empty || actorId == Guid.Empty) throw new DomainException("La clave del recibo y el usuario son obligatorios.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var idempotent = await db.CustomerReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (idempotent is not null)
        {
            if (idempotent.SaleId != saleId || idempotent.Amount != decimal.Round(request.Amount, 2) || idempotent.PaymentMethodId != request.PaymentMethodId || idempotent.Reference != (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim()))
                throw new DomainException("La clave de idempotencia ya pertenece a otro recibo.");
            var existingSale = await db.Sales.AsNoTracking().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).SingleAsync(x => x.Id == saleId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return existingSale;
        }
        var sale = await db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Id = {saleId} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La cuenta por cobrar no existe.");
        var racedReceipt = await db.CustomerReceipts.FromSqlInterpolated($"SELECT * FROM CustomerReceipts WHERE TenantId = {tenantId} AND IdempotencyKey = {request.IdempotencyKey} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (racedReceipt is not null)
        {
            if (racedReceipt.SaleId != saleId || racedReceipt.Amount != decimal.Round(request.Amount, 2) || racedReceipt.PaymentMethodId != request.PaymentMethodId || racedReceipt.Reference != (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim()))
                throw new DomainException("La clave de idempotencia ya pertenece a otro recibo.");
            await transaction.CommitAsync(cancellationToken);
            return sale;
        }
        if (sale.PaymentMethod != PaymentMethod.Credit || sale.CustomerId is null) throw new DomainException("La venta no tiene saldo a crédito.");
        var method = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == request.PaymentMethodId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El medio de pago no existe o está inactivo.");
        if (method.LedgerAccountId is null) throw new DomainException("Configura la cuenta contable del medio de pago antes de cobrar.");
        CashSession? cashSession = null;
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        if (method.Type == PaymentMethodType.Cash)
            cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("Abre el turno de caja para registrar un cobro en efectivo.");
        var receipt = new CustomerReceipt(tenantId, sale.Id, sale.CustomerId.Value, actorId, request.IdempotencyKey, method.Id, request.Amount,
            method.Name, method.Type, request.Reference, method.LedgerAccountId.Value, cashSession?.Id);
        sale.RecordReceivablePayment(receipt);
        db.CustomerReceipts.Add(receipt);
        var accounts = await db.ChartAccounts.Where(x => (x.Id == method.LedgerAccountId || x.Code == "1100") && x.IsActive).ToListAsync(cancellationToken);
        var paymentAccount = accounts.SingleOrDefault(x => x.Id == method.LedgerAccountId && x.CanReceivePayments);
        var receivableAccount = accounts.SingleOrDefault(x => x.Code == "1100");
        if (paymentAccount is null || receivableAccount is null) throw new DomainException("Revisa las cuentas activas de cobro y cuentas por cobrar.");
        var entry = new JournalEntry(tenantId, $"COB-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40],
            DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), $"Cobro de cliente · {sale.Number}", actorId,
            [new JournalEntryLine(tenantId, paymentAccount.Id, paymentAccount.Code, paymentAccount.Name, receipt.Amount, 0, $"{method.Name} · {sale.CustomerName}"),
             new JournalEntryLine(tenantId, receivableAccount.Id, receivableAccount.Code, receivableAccount.Name, 0, receipt.Amount, $"Abono a {sale.Number}")],
            "CUSTOMERRECEIPT", receipt.Id);
        db.JournalEntries.Add(entry);
        if (cashSession is not null) db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, actorId, CashMovementKind.CashIn, receipt.Amount, $"Cobro a cliente · {sale.Number}"));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return sale;
    }

    public async Task<Sale> ReturnSaleAsync(Guid saleId, Guid actorId, CreateSaleReturnRequest request, CancellationToken cancellationToken = default)
    {
        if (actorId == Guid.Empty || request.IdempotencyKey == Guid.Empty || request.Lines.Count is < 1 or > 200 || request.Lines.Any(x => x.SaleLineId == Guid.Empty || x.Quantity <= 0))
            throw new DomainException("La solicitud de devolución debe incluir usuario, clave y cantidades válidas.");
        if (request.Lines.Select(x => x.SaleLineId).Distinct().Count() != request.Lines.Count)
            throw new DomainException("Cada artículo vendido debe aparecer una sola vez en la devolución.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var sale = await db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Id = {saleId} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).ThenInclude(x => x.Lines)
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La venta no existe en esta empresa.");
        var priorReturn = await db.SaleReturns.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (priorReturn is not null)
        {
            EnsureSameSaleReturn(priorReturn, saleId, request);
            await transaction.CommitAsync(cancellationToken);
            return sale;
        }
        if (sale.Status != SaleStatus.Completed) throw new DomainException("No se puede devolver una venta anulada.");

        var linesById = sale.Lines.ToDictionary(x => x.Id);
        var priorReturnLines = sale.Returns.SelectMany(x => x.Lines).GroupBy(x => x.SaleLineId).ToDictionary(x => x.Key, x => x.ToArray());
        var returnId = Guid.NewGuid();
        var returnLines = new List<SaleReturnLine>(request.Lines.Count);
        foreach (var requested in request.Lines)
        {
            if (!linesById.TryGetValue(requested.SaleLineId, out var original)) throw new DomainException("Uno de los artículos no pertenece a la venta seleccionada.");
            var priorLines = priorReturnLines.GetValueOrDefault(original.Id) ?? [];
            var alreadyReturned = priorLines.Sum(x => x.Quantity);
            if (requested.Quantity > original.Quantity - alreadyReturned) throw new DomainException($"La cantidad a devolver supera lo vendido de {original.ProductName}.");
            var remainingUncosted = Math.Max(0, original.UncostedQuantity - alreadyReturned);
            var uncostedQuantity = Math.Min(requested.Quantity, remainingUncosted);
            var costedQuantity = requested.Quantity - uncostedQuantity;
            var cumulativeQuantity = alreadyReturned + requested.Quantity;
            var cumulativeSubtotal = decimal.Round(original.LineTotal * cumulativeQuantity / original.Quantity, 2, MidpointRounding.AwayFromZero);
            var cumulativeTax = decimal.Round(original.TaxAmount * cumulativeQuantity / original.Quantity, 2, MidpointRounding.AwayFromZero);
            var returnSubtotal = cumulativeSubtotal - priorLines.Sum(x => x.LineTotal);
            var returnTax = cumulativeTax - priorLines.Sum(x => x.TaxAmount);
            returnLines.Add(new SaleReturnLine(tenantId, Guid.NewGuid(), returnId, original.Id, original.ProductId, original.Sku,
                original.ProductName, requested.Quantity, costedQuantity, original.UnitPrice, original.TaxRate, original.UnitCost,
                original.DiscountPercent, returnSubtotal, returnTax));
        }
        var subtotal = returnLines.Sum(x => x.LineTotal);
        var taxes = returnLines.Sum(x => x.TaxAmount);
        var returnTotal = decimal.Round(subtotal + taxes, 2, MidpointRounding.AwayFromZero);
        var receivableCredit = Math.Min(returnTotal, sale.BalanceDue);
        var refundAmount = decimal.Round(returnTotal - receivableCredit, 2, MidpointRounding.AwayFromZero);

        TenantPaymentMethod? refundMethod = null;
        CashSession? cashSession = null;
        if (refundAmount > 0)
        {
            if (request.RefundPaymentMethodId is not { } methodId) throw new DomainException("Selecciona el medio de pago para devolver el importe pagado.");
            refundMethod = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == methodId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El medio de reembolso no existe o está inactivo.");
            if (refundMethod.LedgerAccountId is not { } accountId) throw new DomainException("Configura la cuenta contable del medio de reembolso.");
            var refundAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.IsActive &&
                x.Type == AccountType.Asset && x.Code.StartsWith("10"), cancellationToken);
            if (refundAccount is null) throw new DomainException("La cuenta contable del reembolso debe ser una cuenta activa de efectivo, banco o saldo de pago.");
            if (refundMethod.Type == PaymentMethodType.Cash)
                cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                    ?? throw new DomainException("Abre el turno de caja del terminal antes de devolver efectivo.");
        }

        foreach (var line in returnLines)
        {
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE TenantId = {tenantId} AND Id = {line.ProductId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("El producto de la venta ya no existe en el catálogo.");
            var warehouseStock = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {sale.WarehouseId} AND ProductId = {line.ProductId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("No existe saldo de inventario para el almacén original de la venta.");
            warehouseStock.Adjust(line.Quantity);
            product.RestockReturnedInventory(line.Quantity, line.CostedQuantity, line.UnitCost);
            db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.SaleReturn, line.Quantity,
                warehouseStock.Quantity, $"Devolución {sale.Number}", sale.WarehouseId));
        }

        var creditNote = new SaleReturn(tenantId, returnId, sale.Id,
            $"NC-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40], request.IdempotencyKey, returnLines,
            receivableCredit, refundAmount, refundMethod?.Id, refundMethod?.Name, refundMethod?.LedgerAccountId,
            refundMethod?.Type, cashSession?.Id);
        sale.RecordReturn(creditNote);
        db.SaleReturns.Add(creditNote);
        if (creditNote.Total > 0 || creditNote.Lines.Sum(x => x.CostTotal) > 0)
            await PostSaleReturnJournalEntryAsync(db, tenantId, sale, creditNote, actorId, cancellationToken);
        if (cashSession is not null) db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, actorId, CashMovementKind.CashOut,
            refundAmount, $"Reembolso · {creditNote.Number}"));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return sale;
    }

    private async Task PostSaleReturnJournalEntryAsync(StoreDbContext db, Guid tenantId, Sale sale, SaleReturn creditNote, Guid actorId, CancellationToken ct)
    {
        var codes = new[] { "1100", "1200", "2100", "4000", "5000" };
        var accounts = await db.ChartAccounts.Where(x => x.IsActive && (codes.Contains(x.Code) || x.Id == creditNote.LedgerAccountId)).ToListAsync(ct);
        var byCode = accounts.ToDictionary(x => x.Code);
        var byId = accounts.ToDictionary(x => x.Id);
        if (new[] { "1100", "1200", "2100", "4000", "5000" }.Except(byCode.Keys).Any() ||
            (creditNote.LedgerAccountId is { } refundAccountId && !byId.ContainsKey(refundAccountId)))
            throw new DomainException("Faltan las cuentas contables necesarias para emitir la nota de crédito.");
        var lines = new List<JournalEntryLine>();
        if (creditNote.ReceivableCredit > 0)
            lines.Add(new JournalEntryLine(tenantId, byCode["1100"].Id, byCode["1100"].Code, byCode["1100"].Name, 0, creditNote.ReceivableCredit, $"Nota de crédito · {sale.CustomerName}"));
        if (creditNote.RefundAmount > 0 && creditNote.LedgerAccountId is { } ledgerId)
        {
            var account = byId[ledgerId];
            lines.Add(new JournalEntryLine(tenantId, account.Id, account.Code, account.Name, 0, creditNote.RefundAmount, $"Reembolso · {creditNote.PaymentMethodName}"));
        }
        if (creditNote.Subtotal > 0)
            lines.Add(new JournalEntryLine(tenantId, byCode["4000"].Id, byCode["4000"].Code, byCode["4000"].Name, creditNote.Subtotal, 0, $"Devolución de venta · {sale.Number}"));
        if (creditNote.TaxAmount > 0)
            lines.Add(new JournalEntryLine(tenantId, byCode["2100"].Id, byCode["2100"].Code, byCode["2100"].Name, creditNote.TaxAmount, 0, $"Impuesto reversado · {sale.Number}"));
        var cost = creditNote.Lines.Sum(x => x.CostTotal);
        if (cost > 0)
        {
            lines.Add(new JournalEntryLine(tenantId, byCode["1200"].Id, byCode["1200"].Code, byCode["1200"].Name, cost, 0, $"Inventario reintegrado · {sale.Number}"));
            lines.Add(new JournalEntryLine(tenantId, byCode["5000"].Id, byCode["5000"].Code, byCode["5000"].Name, 0, cost, $"Reverso de costo · {sale.Number}"));
        }
        var entryDate = DateOnly.FromDateTime(businessClock.ToBusinessTime(creditNote.CreatedAtUtc).DateTime);
        var number = $"AUTO-{entryDate:yyyyMMdd}-{creditNote.Id:N}"[..36];
        db.JournalEntries.Add(new JournalEntry(tenantId, number, entryDate, $"Nota de crédito {creditNote.Number}", actorId,
            lines, "SALERETURN", creditNote.Id));
    }

    private static void EnsureSameSaleReturn(SaleReturn existing, Guid saleId, CreateSaleReturnRequest request)
    {
        var normalized = request.Lines.OrderBy(x => x.SaleLineId).ToArray();
        var previous = existing.Lines.OrderBy(x => x.SaleLineId).ToArray();
        if (existing.SaleId != saleId || (existing.RefundAmount > 0 && existing.PaymentMethodId != request.RefundPaymentMethodId) || previous.Length != normalized.Length ||
            previous.Where((line, index) => line.SaleLineId != normalized[index].SaleLineId || line.Quantity != normalized[index].Quantity).Any())
            throw new DomainException("La clave de idempotencia ya pertenece a otra devolución.");
    }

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
            lines.Add(new PurchaseOrderLine(product.Id, product.Sku, product.Name, quantity, distinctCosts[0], grouped.Key.TaxRate));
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

    public async Task<PurchaseOrder> RecordSupplierPaymentAsync(Guid purchaseOrderId, Guid paidByUserId, CreateSupplierPaymentRequest request, CancellationToken cancellationToken = default)
    {
        if (request.IdempotencyKey == Guid.Empty) throw new DomainException("La clave del pago es obligatoria.");
        if (paidByUserId == Guid.Empty) throw new DomainException("No se pudo identificar al usuario que registra el pago.");
        if (request.SupplierInvoiceId is null || request.SupplierInvoiceId == Guid.Empty)
            throw new DomainException("Selecciona una factura abierta. Los anticipos a proveedores se registran desde su módulo de anticipos.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var order = await db.PurchaseOrders
            .FromSqlInterpolated($"SELECT * FROM PurchaseOrders WHERE Id = {purchaseOrderId} AND TenantId = {tenantId} FOR UPDATE")
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La orden de compra no existe.");
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);

        var existingPayment = await db.SupplierPayments.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (existingPayment is not null)
        {
            var sameRequest = existingPayment.PurchaseOrderId == order.Id
                && existingPayment.Amount == decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero)
                && existingPayment.Method == request.Method
                && existingPayment.RegisterCode == registerCode
                && existingPayment.Reference == (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim())
                && existingPayment.SupplierInvoiceId == request.SupplierInvoiceId;
            if (sameRequest) return order;
            throw new DomainException("La clave de idempotencia ya corresponde a otro pago.");
        }

        var supplierInvoiceId = request.SupplierInvoiceId.Value;
        var invoice = await db.SupplierInvoices
            .FromSqlInterpolated($"SELECT * FROM SupplierInvoices WHERE TenantId = {tenantId} AND Id = {supplierInvoiceId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La factura del proveedor no existe en esta empresa.");
        if (invoice.PurchaseOrderId != order.Id)
            throw new DomainException("La factura seleccionada no pertenece a la orden de compra.");
        var allocated = await db.SupplierPayments.AsNoTracking()
            .Where(payment => payment.SupplierInvoiceId == invoice.Id)
            .Select(payment => (decimal?)payment.Amount).SumAsync(cancellationToken) ?? 0m;
        if (request.Amount > invoice.Total - allocated)
            throw new DomainException("El pago supera el saldo pendiente de la factura del proveedor.");

        CashSession? cashSession = null;
        if (request.Method == SupplierPaymentMethod.Cash)
        {
            if (!await db.PosRegisters.AnyAsync(x => x.Code == registerCode && x.IsActive, cancellationToken))
                throw new DomainException("El terminal seleccionado no existe o está inactivo.");
            cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("Para pagar en efectivo debe estar abierto el turno del terminal seleccionado.");
        }

        var ledgerCode = request.Method switch
        {
            SupplierPaymentMethod.Cash => "1000",
            SupplierPaymentMethod.BankTransfer or SupplierPaymentMethod.Check => "1010",
            SupplierPaymentMethod.Card => "1020",
            _ => "1030"
        };
        var paymentAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == ledgerCode && x.IsActive, cancellationToken);
        if (paymentAccount is null || !paymentAccount.CanReceivePayments)
            throw new DomainException("Activa una cuenta de caja, banco o saldo de pago para registrar abonos a proveedores.");
        var payment = new SupplierPayment(tenantId, order.Id, paidByUserId, request.IdempotencyKey, request.Amount,
            request.Method, request.Reference, cashSession?.Id, paymentAccount.Id, registerCode, request.SupplierInvoiceId);
        order.RecordPayment(payment);
        db.SupplierPayments.Add(payment);
        var payableAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "2000" && x.IsActive, cancellationToken)
            ?? throw new DomainException("La cuenta de cuentas por pagar está inactiva o no existe.");
        var paymentEntry = new JournalEntry(tenantId, $"PAG-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40],
            DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), $"Pago a proveedor {order.Number}", paidByUserId,
            [new JournalEntryLine(tenantId, payableAccount.Id, payableAccount.Code, payableAccount.Name, payment.Amount, 0, $"Abono · {order.SupplierName}"),
             new JournalEntryLine(tenantId, paymentAccount.Id, paymentAccount.Code, paymentAccount.Name, 0, payment.Amount, $"Pago {request.Method} · {order.Number}")],
            "SUPPLIERPAYMENT", payment.Id);
        db.JournalEntries.Add(paymentEntry);
        if (cashSession is not null)
            db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, paidByUserId, CashMovementKind.CashOut,
                payment.Amount, $"Pago a proveedor · {order.Number}"));

        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo persistir el pago de proveedor {PurchaseOrderId}.", purchaseOrderId);
            throw new DomainException("El pago no se pudo registrar; verifica si la clave ya se usó e inténtalo de nuevo.");
        }
        await transaction.CommitAsync(cancellationToken);
        return order;
    }


}
