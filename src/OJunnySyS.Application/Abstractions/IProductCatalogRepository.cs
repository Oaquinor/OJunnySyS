using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Application.Abstractions;

public interface IProductCatalogRepository
{
    Task<IReadOnlyList<Product>> GetProductsPageAsync(string? query, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<int> CountProductsAsync(string? query, bool includeInactive, CancellationToken cancellationToken = default);
    Task<ProductCatalogSummaryDto> GetProductCatalogSummaryAsync(int lowStockThreshold, CancellationToken cancellationToken = default);
    Task<InventoryValuationDto> GetInventoryValuationAsync(CancellationToken cancellationToken = default);
}
