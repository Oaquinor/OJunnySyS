using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfProductCatalogRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IProductCatalogRepository
{
    public async Task<IReadOnlyList<Product>> GetProductsPageAsync(string? query, bool includeInactive, int page,
        int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var products = ProductCatalogQueries.Filter(db.Products.AsNoTracking().WithTaxProfile(), query, includeInactive);
        var size = Math.Clamp(pageSize, 1, 100);
        return await products.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<int> CountProductsAsync(string? query, bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await ProductCatalogQueries.Filter(db.Products.AsNoTracking(), query, includeInactive).CountAsync(cancellationToken);
    }

    public async Task<ProductCatalogSummaryDto> GetProductCatalogSummaryAsync(int lowStockThreshold, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var active = db.Products.AsNoTracking().Where(x => x.IsActive);
        var count = await active.CountAsync(cancellationToken);
        var lowStock = await active.CountAsync(x => x.StockOnHand <= lowStockThreshold, cancellationToken);
        var units = await active.SumAsync(x => (long?)x.StockOnHand, cancellationToken) ?? 0L;
        return new ProductCatalogSummaryDto(count, lowStock, units);
    }

    public async Task<InventoryValuationDto> GetInventoryValuationAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var inventory = db.Products.AsNoTracking().Where(x => x.IsActive);
        var grossValue = await inventory.SumAsync(x => x.UnitCost * x.StockOnHand, cancellationToken);
        var uncostedValue = await inventory.SumAsync(x => x.UnitCost * x.UncostedQuantity, cancellationToken);
        var uncostedUnits = await inventory.SumAsync(x => x.UncostedQuantity, cancellationToken);
        return new InventoryValuationDto(Math.Max(0m, grossValue - uncostedValue), uncostedUnits);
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
