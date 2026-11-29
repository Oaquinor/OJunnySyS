using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Customers;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfCustomerCatalogRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : ICustomerCatalogRepository
{
    public async Task<IReadOnlyList<Customer>> GetCustomersPageAsync(string? query, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var size = Math.Clamp(pageSize, 1, 100);
        return await CustomerQueries.Filter(db.Customers.AsNoTracking(), query).OrderBy(x => x.FirstName).ThenBy(x => x.LastName).ThenBy(x => x.Id)
            .Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<int> CountCustomersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await CustomerQueries.Filter(db.Customers.AsNoTracking(), query).CountAsync(cancellationToken);
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}

internal static class CustomerQueries
{
    public static IQueryable<Customer> Filter(IQueryable<Customer> customers, string? query)
    {
        customers = customers.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            customers = customers.Where(x => x.FirstName.Contains(term) || x.LastName.Contains(term)
                || (x.FirstName + " " + x.LastName).Contains(term) || x.Email.Contains(term)
                || x.Phone.Contains(term) || (x.Company != null && x.Company.Contains(term)));
        }
        return customers;
    }
}
