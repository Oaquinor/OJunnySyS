using Microsoft.EntityFrameworkCore;
using System.Data;
using OJunnySyS.Application.Abstractions;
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
        var term = search?.Trim() ?? "";
        var folio = SalesFolio.FromSearch(term);
        IQueryable<Sale> query = db.Sales;
        if (folio is not null)
        {
            // Tenant and digits-only pattern are parameters. Filter before counting and paging.
            var tenantId = tenantContext.GetRequiredTenantId();
            var pattern = SalesFolio.Pattern(folio);
            query = db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Number REGEXP {pattern}");
        }
        query = query.AsNoTracking().AsSplitQuery()
            .Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns);
        if (status is { } selectedStatus) query = query.Where(x => x.Status == selectedStatus);
        if (folio is null && term.Length != 0)
        {
            // Quoting a short number explicitly requests the original substring search.
            if (term.Length > 2 && term[0] == '"' && term[^1] == '"' && SalesFolio.FromSearch(term[1..^1]) is not null)
                term = term[1..^1];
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
        return await SalesInPeriod(db, from, to, warehouseId, sellerUserId, documentNumber).ToListAsync(cancellationToken);
    }

    public async Task<SalesReportSource> GetSalesReportSourceAsync(DateTimeOffset from, DateTimeOffset to,
        Guid? warehouseId = null, Guid? sellerUserId = null, string? documentNumber = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var query = SalesInPeriod(db, from, to, warehouseId, sellerUserId, documentNumber);
        var sales = await query.ToListAsync(cancellationToken);
        var selectedSales = query.Where(x => x.Status == SaleStatus.Completed && x.PaymentMethod == PaymentMethod.Credit)
            .Select(x => x.Id);
        var advances = await db.CustomerAdvanceApplications.AsNoTracking()
            .Where(x => selectedSales.Contains(x.SaleId))
            .GroupBy(x => x.SaleId)
            .Select(group => new { SaleId = group.Key, Amount = group.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.SaleId, x => x.Amount, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SalesReportSource(sales, advances);
    }

    private static IQueryable<Sale> SalesInPeriod(StoreDbContext db, DateTimeOffset from, DateTimeOffset to,
        Guid? warehouseId, Guid? sellerUserId, string? documentNumber)
    {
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
        return query;
    }
}

/// <summary>Short references for the sales directory. Never used as keys or document numbers.</summary>
public static class SalesFolio
{
    public static string? FromSearch(string? search)
    {
        var digits = search?.Trim();
        if (string.IsNullOrEmpty(digits)) return null;
        if (digits.StartsWith("VT-", StringComparison.OrdinalIgnoreCase)) digits = digits[3..];
        else if (digits[0] == '#') digits = digits[1..].TrimStart();
        if (digits.Length is 0 or > 64 || !digits.All(char.IsAsciiDigit)) return null;
        var value = digits.TrimStart('0');
        return value.Length == 0 ? "0" : value;
    }

    public static string? FromOfficialNumber(string number)
    {
        var start = number.Length;
        while (start > 0 && char.IsAsciiDigit(number[start - 1])) start--;
        return start == number.Length ? null : FromSearch(number[start..]);
    }

    public static string Pattern(string folio) =>
        "(^|[^0-9])0*" + (FromSearch(folio) ?? throw new ArgumentException("Folio no válido.", nameof(folio))) + "$";
}
