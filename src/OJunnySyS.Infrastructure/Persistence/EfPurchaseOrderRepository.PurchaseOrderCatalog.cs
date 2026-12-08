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

public sealed partial class EfPurchaseOrderRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext, ITenantAccessGuard tenantAccess, IBusinessClock businessClock, ILogger<EfPurchaseOrderRepository> logger) : IPurchaseOrderRepository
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

    private static int SumQuantities(IEnumerable<int> quantities)
    {
        try { return quantities.Aggregate(0, (sum, quantity) => checked(sum + quantity)); }
        catch (OverflowException) { throw new DomainException("La cantidad total supera el límite permitido."); }
    }

    public async Task<PurchaseOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.PurchaseOrders.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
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
}
