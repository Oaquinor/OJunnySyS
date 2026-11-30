using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Application.Services;

public sealed class ProductCatalogService(IProductCatalogRepository repository)
{
    public async Task<IReadOnlyList<ProductDto>> SearchAsync(string? query, bool includeInactive = false, CancellationToken cancellationToken = default) =>
        (await repository.SearchProductsAsync(query, includeInactive, cancellationToken)).Select(Map).ToArray();

    public async Task<IReadOnlyList<ProductDto>> SearchInWarehouseAsync(string? query, Guid warehouseId, Guid? priceListId = null, CancellationToken cancellationToken = default) =>
        (await repository.SearchProductsInWarehouseAsync(query, warehouseId, priceListId, cancellationToken))
        .Select(item => Map(item.Product) with { StockOnHand = item.WarehouseStock, UnitPrice = item.EffectivePrice ?? item.Product.UnitPrice }).ToArray();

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

    public async Task<ProductDto> CreateAsync(string sku, string name, string category, decimal unitPrice, int stock, string? barcode,
        decimal? taxRateOverride = null, decimal? initialUnitCost = null, Guid? taxProfileId = null, string? imageUrl = null,
        Guid? initialWarehouseId = null, Guid? productCategoryId = null, CancellationToken cancellationToken = default) =>
        Map(await repository.CreateProductAsync(sku, name, category, unitPrice, stock, barcode, taxRateOverride, initialUnitCost,
            taxProfileId, imageUrl, initialWarehouseId, productCategoryId, cancellationToken));

    public async Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken = default) =>
        Map(await repository.UpdateProductAsync(id, request, cancellationToken));

    public async Task<ProductDto> SetActiveAsync(Guid id, SetProductActiveRequest request, CancellationToken cancellationToken = default) =>
        Map(await repository.SetProductActiveAsync(id, request, cancellationToken));

    private static ProductDto Map(Product product) => new(product.Id, product.Sku, product.Name, product.Category,
        product.UnitPrice, product.StockOnHand, product.Barcode, product.IsActive, product.Revision,
        product.TaxRateOverride, product.TaxProfileId, product.TaxProfile?.Name, product.TaxProfile?.Rate,
        product.ImageUrl, product.ProductCategoryId);
}
