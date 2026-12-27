using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Application.Abstractions;

public interface IProductCatalogRepository
{
    Task<IReadOnlyList<Product>> SearchProductsAsync(string? query, bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductStockSnapshot>> SearchProductsInWarehouseAsync(string? query, Guid warehouseId, Guid? priceListId = null, CancellationToken cancellationToken = default, bool inStockOnly = false);
    Task<IReadOnlyList<Product>> GetProductsPageAsync(string? query, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<int> CountProductsAsync(string? query, bool includeInactive, CancellationToken cancellationToken = default);
    Task<ProductCatalogSummaryDto> GetProductCatalogSummaryAsync(int lowStockThreshold, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductStockSnapshot>> GetReplenishmentCandidatesAsync(Guid warehouseId, int target, CancellationToken cancellationToken = default);
    Task<InventoryValuationDto> GetInventoryValuationAsync(CancellationToken cancellationToken = default);
    Task<Product> CreateProductAsync(string sku, string name, string category, decimal unitPrice, int stock, string? barcode,
        decimal? taxRateOverride = null, decimal? initialUnitCost = null, Guid? taxProfileId = null, string? imageUrl = null,
        Guid? initialWarehouseId = null, Guid? productCategoryId = null, CancellationToken cancellationToken = default,
        string? variantFamily = null, string? variantLabel = null);
    Task<Product> UpdateProductAsync(Guid productId, UpdateProductRequest request, CancellationToken cancellationToken = default);
    Task<Product> SetProductActiveAsync(Guid productId, SetProductActiveRequest request, CancellationToken cancellationToken = default);
    Task<ProductImportPreview> PreviewProductImportAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken cancellationToken = default);
    Task<ProductImportResult> ImportProductsAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken cancellationToken = default);
}
