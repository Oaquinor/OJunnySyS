using Microsoft.EntityFrameworkCore;
using System.Data;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPayablesRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IPayablesRepository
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
                .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m,
            CreditAmount = (db.SupplierCreditNotes.AsNoTracking().Where(note => note.SupplierInvoiceId == invoice.Id)
                .Select(note => (decimal?)note.AppliedToInvoiceAmount).Sum() ?? 0m)
                + (db.SupplierCreditApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                    .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
                + (db.SupplierAdvanceApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                    .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
        });
        var groupedBands = await invoiceBalances
            .Where(item => item.Invoice.Total - item.AmountPaid - item.CreditAmount > 0)
            .Select(item => new { item.Invoice.DueDate, BalanceDue = item.Invoice.Total - item.AmountPaid - item.CreditAmount })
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
                    .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m,
                CreditAmount = (db.SupplierCreditNotes.AsNoTracking().Where(note => note.SupplierInvoiceId == invoice.Id)
                    .Select(note => (decimal?)note.AppliedToInvoiceAmount).Sum() ?? 0m)
                    + (db.SupplierCreditApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                        .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
                    + (db.SupplierAdvanceApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                        .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
            })
            .Where(item => item.Invoice.Total - item.AmountPaid - item.CreditAmount > 0)
            .OrderBy(item => item.Invoice.DueDate)
            .ThenBy(item => item.Invoice.PurchaseOrderId)
            .ThenBy(item => item.Invoice.Id)
            .Skip((resolvedPage - 1) * size)
            .Take(size)
            .Select(item => new PayableBalanceDto(item.Invoice.PurchaseOrderId, item.Invoice.PurchaseOrderNumber,
                item.Invoice.SupplierName, item.Invoice.Reference, item.Invoice.DueDate, item.Invoice.Total,
                item.AmountPaid, item.Invoice.Total - item.AmountPaid - item.CreditAmount,
                item.Invoice.Id, item.Invoice.InvoiceNumber, item.CreditAmount))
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
                    .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m,
                CreditAmount = (db.SupplierCreditNotes.AsNoTracking().Where(note => note.SupplierInvoiceId == invoice.Id)
                    .Select(note => (decimal?)note.AppliedToInvoiceAmount).Sum() ?? 0m)
                    + (db.SupplierCreditApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                        .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
                    + (db.SupplierAdvanceApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                        .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
            })
            .Where(item => item.Invoice.Total - item.AmountPaid - item.CreditAmount > 0)
            .Select(item => new
            {
                item.Invoice.PurchaseOrderId,
                Number = item.Invoice.PurchaseOrderNumber,
                item.Invoice.SupplierName, item.Invoice.Reference, item.Invoice.DueDate, item.Invoice.Total,
                item.AmountPaid,
                BalanceDue = item.Invoice.Total - item.AmountPaid - item.CreditAmount,
                item.CreditAmount,
                SupplierInvoiceId = (Guid?)item.Invoice.Id,
                InvoiceNumber = (string?)item.Invoice.InvoiceNumber
            });

        return invoices.Select(item => new PayableBalanceDto(item.PurchaseOrderId, item.Number,
            item.SupplierName, item.Reference, item.DueDate, item.Total, item.AmountPaid, item.BalanceDue,
            item.SupplierInvoiceId, item.InvoiceNumber, item.CreditAmount));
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
}
