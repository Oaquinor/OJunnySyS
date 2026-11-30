using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfSalesRepository
{
    public async Task<IReadOnlyList<Sale>> GetRecentSalesAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Sales.AsNoTracking().AsSplitQuery().Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns)
            .OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 100)).ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<Sale>> GetPageAsync(string? search, SaleStatus? status, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        IQueryable<Sale> query = db.Sales.AsNoTracking().AsSplitQuery()
            .Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns);
        if (status is { } selectedStatus) query = query.Where(x => x.Status == selectedStatus);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Number.Contains(term) || x.CustomerName.Contains(term)
                || (x.SellerName != null && x.SellerName.Contains(term))
                || x.Returns.Any(returned => returned.Number.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<Sale>(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<Sale>> GetSalesInPeriodAsync(DateTimeOffset from, DateTimeOffset to, Guid? warehouseId = null,
        Guid? sellerUserId = null, string? documentNumber = null, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = db.Sales.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts)
            .Include(x => x.Returns).ThenInclude(x => x.Lines)
            .Where(x => (x.CreatedAtUtc >= from && x.CreatedAtUtc < to)
                || x.Returns.Any(credit => credit.CreatedAtUtc >= from && credit.CreatedAtUtc < to));
        if (warehouseId is { } warehouse) query = query.Where(x => x.WarehouseId == warehouse);
        if (sellerUserId is { } seller) query = query.Where(x => x.SellerUserId == seller);
        if (!string.IsNullOrWhiteSpace(documentNumber))
        {
            var term = documentNumber.Trim();
            query = query.Where(x => x.Number.Contains(term) || x.Returns.Any(credit => credit.Number.Contains(term)));
        }
        return await query.ToListAsync(cancellationToken);
    }
}
