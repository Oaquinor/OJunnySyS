using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfStoreRepository
{
    public async Task<IReadOnlyList<Product>> SearchProductsAsync(string? query, bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var products = ProductCatalogQueries.Filter(db.Products.AsNoTracking().WithTaxProfile(), query, includeInactive);
        return await products.OrderBy(x => x.Name).Take(100).ToListAsync(cancellationToken);
    }
}
