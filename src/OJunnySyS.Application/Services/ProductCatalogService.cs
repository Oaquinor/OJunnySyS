using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Application.Services;

public sealed class ProductCatalogService(IProductCatalogRepository repository)
{
    public async Task<PagedResult<ProductDto>> GetPageAsync(string? query, bool includeInactive, int page, int pageSize = 25, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await repository.CountProductsAsync(query, includeInactive, cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var products = await repository.GetProductsPageAsync(query, includeInactive, page, pageSize, cancellationToken);
        return new PagedResult<ProductDto>(products.Select(Map).ToArray(), page, pageSize, total);
    }

    public Task<ProductCatalogSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default) =>
        repository.GetProductCatalogSummaryAsync(ProductCatalogPolicy.LowStockThreshold, cancellationToken);

    public Task<InventoryValuationDto> GetValuationAsync(CancellationToken cancellationToken = default) =>
        repository.GetInventoryValuationAsync(cancellationToken);

    private static ProductDto Map(Product product) => new(product.Id, product.Sku, product.Name, product.Category,
        product.UnitPrice, product.StockOnHand, product.Barcode, product.IsActive, product.Revision,
        product.TaxRateOverride, product.TaxProfileId, product.TaxProfile?.Name, product.TaxProfile?.Rate,
        product.ImageUrl, product.ProductCategoryId);
}
