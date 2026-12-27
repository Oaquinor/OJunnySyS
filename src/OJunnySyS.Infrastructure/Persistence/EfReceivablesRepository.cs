using Microsoft.EntityFrameworkCore;
using System.Data;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfReceivablesRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess,
    IBusinessClock businessClock) : IReceivablesRepository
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
    public async Task<ReceivablesAgingPageData> GetOpenReceivablesPageAsync(DateOnly asOfDate, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var thirtyDaysAgo = asOfDate.AddDays(-30);
        var sixtyDaysAgo = asOfDate.AddDays(-60);
        var ninetyDaysAgo = asOfDate.AddDays(-90);
        var endUtc = businessClock.GetUtcRange(asOfDate, asOfDate).EndUtc;
        var receipts = db.CustomerReceipts.AsNoTracking().ThroughAccountingCutoff(db, "CUSTOMERRECEIPT", asOfDate, endUtc);
        var advances = db.CustomerAdvanceApplications.AsNoTracking().ThroughAccountingCutoff(db, "CUSTOMERADVANCEAPPLICATION", asOfDate, endUtc);
        var returns = db.SaleReturns.AsNoTracking().ThroughAccountingCutoff(db, "SALERETURN", asOfDate, endUtc);
        var receivables = db.Sales.AsNoTracking()
            .ThroughAccountingCutoff(db, "SALE", asOfDate, endUtc)
            .Where(sale => sale.PaymentMethod == PaymentMethod.Credit && sale.Status == SaleStatus.Completed && sale.CustomerId != null)
            .Select(sale => new
            {
                Sale = sale,
                AmountPaid = (db.SalePayments.AsNoTracking().Where(payment => payment.SaleId == sale.Id && payment.CreatedAtUtc < endUtc)
                    .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m)
                    + (receipts.Where(receipt => receipt.SaleId == sale.Id)
                        .Select(receipt => (decimal?)receipt.Amount).Sum() ?? 0m),
                AdvanceApplied = advances.Where(application => application.SaleId == sale.Id)
                    .Select(application => (decimal?)application.Amount).Sum() ?? 0m,
                ReturnedTotal = returns.Where(returned => returned.SaleId == sale.Id)
                    .Select(returned => (decimal?)returned.Total).Sum() ?? 0m
            })
            .Where(item => item.Sale.Total - item.AmountPaid - item.AdvanceApplied - item.ReturnedTotal > 0m)
            .Select(item => new
            {
                SaleId = item.Sale.Id,
                Number = item.Sale.Number,
                CustomerId = item.Sale.CustomerId!.Value,
                CustomerName = item.Sale.CustomerName,
                DueDate = item.Sale.DueDate,
                IssuedAtUtc = item.Sale.CreatedAtUtc,
                Total = item.Sale.Total,
                item.AmountPaid, item.AdvanceApplied, item.ReturnedTotal,
                BalanceDue = item.Sale.Total - item.AmountPaid - item.AdvanceApplied - item.ReturnedTotal
            });
        var groupedBands = await receivables.Select(item => new
        {
            Bucket = item.DueDate == null ? 5 : item.DueDate >= asOfDate ? 0
                : item.DueDate >= thirtyDaysAgo ? 1
                : item.DueDate >= sixtyDaysAgo ? 2
                : item.DueDate >= ninetyDaysAgo ? 3 : 4,
            item.BalanceDue
        }).GroupBy(item => item.Bucket)
            .Select(group => new { Bucket = group.Key, Count = group.Count(), Balance = group.Sum(item => item.BalanceDue) })
            .ToListAsync(cancellationToken);
        var byBucket = groupedBands.ToDictionary(x => x.Bucket, x => x);
        var labels = new[] { "Vigente", "1–30 días", "31–60 días", "61–90 días", "Más de 90 días", "Sin vencimiento" };
        var bands = labels.Select((label, index) => byBucket.TryGetValue(index, out var bucket)
            ? new ReceivableAgingBucketDto(label, bucket.Count, bucket.Balance)
            : new ReceivableAgingBucketDto(label, 0, 0m)).ToArray();
        var summary = new ReceivablesAgingSummary(bands.Sum(x => x.Count), bands.Sum(x => x.Balance), bands);
        var size = Math.Clamp(pageSize, 1, 100);
        var totalPages = Math.Max(1, (int)Math.Ceiling(summary.OpenInvoices / (double)size));
        var resolvedPage = Math.Clamp(page, 1, totalPages);
        var pageItems = await receivables.OrderBy(x => x.DueDate).ThenByDescending(x => x.BalanceDue).ThenBy(x => x.SaleId)
            .Skip((resolvedPage - 1) * size).Take(size)
            .Select(x => new { x.SaleId, x.Number, x.CustomerId, x.CustomerName, x.DueDate, x.IssuedAtUtc, x.Total, x.AmountPaid, x.BalanceDue, x.AdvanceApplied, x.ReturnedTotal })
            .ToListAsync(cancellationToken);
        var items = pageItems.Select(x => new ReceivableDto(x.SaleId, x.Number, x.CustomerId, x.CustomerName,
            x.DueDate, x.IssuedAtUtc, x.Total, x.AmountPaid, x.BalanceDue, x.AdvanceApplied, x.ReturnedTotal)).ToArray();
        await transaction.CommitAsync(cancellationToken);
        return new ReceivablesAgingPageData(summary, items, resolvedPage, size);
    }

}
