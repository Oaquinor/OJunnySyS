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
    ITenantAccessGuard tenantAccess,
    IBusinessClock businessClock) : IPayablesRepository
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
        var endUtc = businessClock.GetUtcRange(asOfDate, asOfDate).EndUtc;
        var invoiceBalances = QueryInvoiceBalances(db, asOfDate, endUtc);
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
        var grniSnapshots = QueryGrniSnapshots(db, asOfDate, endUtc);
        var today = DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime);
        if (asOfDate < today && await grniSnapshots.AnyAsync(x => x.CurrentReceivedAmount != x.PostedReceivedAmount, cancellationToken))
            throw new DomainException("No se puede reconstruir este corte: hay recepciones sin historial contable completo. Revisa y concilia esas recepciones antes de consultar fechas anteriores.");
        var grniAmounts = grniSnapshots
            .Select(item => (item.CurrentReceivedAmount != item.PostedReceivedAmount ? item.CurrentReceivedAmount : item.ReceivedAmount) - item.Invoiced)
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
        var items = await invoiceBalances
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

    internal static IQueryable<InvoiceBalanceSnapshot> QueryInvoiceBalances(StoreDbContext db, DateOnly date, DateTimeOffset endUtc)
    {
        var invoices = db.SupplierInvoices.AsNoTracking().ThroughAccountingCutoff(db, "SUPPLIERINVOICE", date, endUtc);
        var payments = db.SupplierPayments.AsNoTracking().ThroughAccountingCutoff(db, "SUPPLIERPAYMENT", date, endUtc);
        var notes = db.SupplierCreditNotes.AsNoTracking().ThroughAccountingCutoff(db, "SUPPLIERCREDITNOTE", date, endUtc);
        var credits = db.SupplierCreditApplications.AsNoTracking().ThroughAccountingCutoff(db, "SUPPLIERCREDITAPPLICATION", date, endUtc);
        var advances = db.SupplierAdvanceApplications.AsNoTracking().ThroughAccountingCutoff(db, "SUPPLIERADVANCEAPPLICATION", date, endUtc);
        return invoices.Select(invoice => new InvoiceBalanceSnapshot
        {
            Invoice = invoice,
            AmountPaid = payments.Where(x => x.SupplierInvoiceId == invoice.Id).Select(x => (decimal?)x.Amount).Sum() ?? 0m,
            CreditAmount = (notes.Where(x => x.SupplierInvoiceId == invoice.Id).Select(x => (decimal?)x.AppliedToInvoiceAmount).Sum() ?? 0m)
                + (credits.Where(x => x.SupplierInvoiceId == invoice.Id).Select(x => (decimal?)x.Amount).Sum() ?? 0m)
                + (advances.Where(x => x.SupplierInvoiceId == invoice.Id).Select(x => (decimal?)x.Amount).Sum() ?? 0m)
        });
    }

    internal static IQueryable<GrniSnapshot> QueryGrniSnapshots(StoreDbContext db, DateOnly date, DateTimeOffset endUtc)
    {
        var invoices = db.SupplierInvoices.AsNoTracking().ThroughAccountingCutoff(db, "SUPPLIERINVOICE", date, endUtc);
        return db.PurchaseOrders.AsNoTracking().Where(order => order.Status != PurchaseStatus.Cancelled)
            .Select(order => new GrniSnapshot
            {
                CurrentReceivedAmount = db.PurchaseOrderLines.Where(line => line.PurchaseOrderId == order.Id)
                    .Select(line => (decimal?)(Math.Round(line.UnitCost * line.ReceivedQuantity, 2)
                        + Math.Round(Math.Round(line.UnitCost * line.ReceivedQuantity, 2) * line.TaxRate, 2))).Sum() ?? 0m,
                PostedReceivedAmount = (from batch in db.PurchaseReceiptBatches
                    join entry in db.JournalEntries on new { batch.TenantId, SourceId = (Guid?)batch.Id } equals new { entry.TenantId, entry.SourceId }
                    where batch.PurchaseOrderId == order.Id && entry.SourceType == "PURCHASERECEIPT"
                    select (decimal?)entry.TotalCredit).Sum() ?? 0m,
                ReceivedAmount = (from batch in db.PurchaseReceiptBatches
                    join entry in db.JournalEntries on new { batch.TenantId, SourceId = (Guid?)batch.Id } equals new { entry.TenantId, entry.SourceId }
                    where batch.PurchaseOrderId == order.Id && entry.SourceType == "PURCHASERECEIPT" && entry.EntryDate <= date
                    select (decimal?)entry.TotalCredit).Sum() ?? 0m,
                Invoiced = invoices.Where(invoice => invoice.PurchaseOrderId == order.Id).Select(invoice => (decimal?)invoice.Total).Sum() ?? 0m
            });
    }

    internal sealed class InvoiceBalanceSnapshot
    {
        public SupplierInvoice Invoice { get; init; } = null!;
        public decimal AmountPaid { get; init; }
        public decimal CreditAmount { get; init; }
    }
    internal sealed class GrniSnapshot
    {
        public decimal CurrentReceivedAmount { get; init; }
        public decimal PostedReceivedAmount { get; init; }
        public decimal ReceivedAmount { get; init; }
        public decimal Invoiced { get; init; }
    }
}
