using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Infrastructure.Persistence;

internal static class ProductCatalogQueries
{
    public static IQueryable<Product> Filter(IQueryable<Product> products, string? query, bool includeInactive)
    {
        if (!includeInactive) products = products.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            products = products.Where(x => x.Name.Contains(term) || x.Sku.Contains(term)
                || (x.Barcode != null && x.Barcode.Contains(term)));
        }
        return products;
    }

    public static IQueryable<Product> WithTaxProfile(this IQueryable<Product> products) =>
        products.Include(product => product.TaxProfile);
}
