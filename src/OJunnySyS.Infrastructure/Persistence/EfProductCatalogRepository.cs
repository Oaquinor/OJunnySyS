using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfProductCatalogRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess,
    ILogger<EfProductCatalogRepository> logger) : IProductCatalogRepository
{
    public async Task<IReadOnlyList<Product>> SearchProductsAsync(string? query, bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var products = ProductCatalogQueries.Filter(db.Products.AsNoTracking().WithTaxProfile(), query, includeInactive);
        return await products.OrderBy(x => x.Name).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductStockSnapshot>> SearchProductsInWarehouseAsync(string? query, Guid warehouseId, Guid? priceListId = null, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("El almacén del terminal no existe o está inactivo.");
        if (priceListId is { } selectedPriceListId && !await db.PriceLists.AnyAsync(x => x.Id == selectedPriceListId && x.IsActive, cancellationToken))
            throw new DomainException("La lista de precios no existe o está inactiva en esta empresa.");
        var products = from stock in db.WarehouseStocks.AsNoTracking()
                       join product in db.Products.AsNoTracking().WithTaxProfile()
                           on new { stock.TenantId, stock.ProductId } equals new { product.TenantId, ProductId = product.Id }
                       where stock.WarehouseId == warehouseId && product.IsActive
                       select new { Product = product, stock.Quantity };
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            products = products.Where(item => item.Product.Name.Contains(term) || item.Product.Sku.Contains(term)
                || (item.Product.Barcode != null && item.Product.Barcode.Contains(term)));
        }
        var page = await products.OrderBy(item => item.Product.Name).Take(100)
            .Select(item => new ProductStockSnapshot(item.Product, item.Quantity)).ToListAsync(cancellationToken);
        if (priceListId is not { } listId || page.Count == 0) return page;
        var productIds = page.Select(x => x.Product.Id).ToArray();
        var overrides = await db.ProductPrices.AsNoTracking().Where(x => x.PriceListId == listId && productIds.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, x => x.UnitPrice, cancellationToken);
        return page.Select(item => overrides.TryGetValue(item.Product.Id, out var price)
            ? item with { EffectivePrice = price } : item).ToArray();
    }

    public async Task<Product> CreateProductAsync(string sku, string name, string category, decimal unitPrice, int stock, string? barcode,
        decimal? taxRateOverride = null, decimal? initialUnitCost = null, Guid? taxProfileId = null, string? imageUrl = null,
        Guid? initialWarehouseId = null, Guid? productCategoryId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        if (taxProfileId is { } selectedTaxId && !await db.TaxProfiles.AnyAsync(x => x.Id == selectedTaxId && x.IsActive, cancellationToken))
            throw new DomainException("El perfil de impuesto seleccionado no existe o está inactivo en esta empresa.");
        ProductCategory? productCategory = null;
        if (productCategoryId is { } selectedCategoryId)
        {
            productCategory = await db.ProductCategories.Include(item => item.ParentCategory)
                .SingleOrDefaultAsync(item => item.Id == selectedCategoryId && item.IsActive, cancellationToken)
                ?? throw new DomainException("El grupo o subgrupo seleccionado no existe o está inactivo.");
            category = productCategory.DisplayPath;
        }
        var product = new Product(tenantId, sku, name, category, unitPrice, stock, barcode, taxRateOverride,
            initialUnitCost, taxProfileId, imageUrl, productCategory?.Id);
        if (await db.Products.AnyAsync(item => item.Sku == product.Sku || (product.Barcode != null && item.Barcode == product.Barcode), cancellationToken))
            throw new DomainException("Ya existe un producto con ese SKU o código de barras.");
        var warehouses = await db.Warehouses.Where(item => item.IsActive).OrderBy(item => item.Code).ToListAsync(cancellationToken);
        var mainWarehouse = warehouses.SingleOrDefault(item => item.Code == "MAIN")
            ?? throw new DomainException("Configura el almacén principal antes de crear productos.");
        var stockWarehouse = initialWarehouseId is { } selectedWarehouseId
            ? warehouses.SingleOrDefault(item => item.Id == selectedWarehouseId)
                ?? throw new DomainException("El almacén inicial no existe o está inactivo en esta empresa.")
            : mainWarehouse;
        db.Products.Add(product);
        foreach (var warehouse in warehouses)
            db.WarehouseStocks.Add(new WarehouseStock(tenantId, warehouse.Id, product.Id, warehouse.Id == stockWarehouse.Id ? stock : 0));
        if (stock > 0) db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id,
            InventoryMovementType.StockAdjustment, stock, stock, "Existencias iniciales del producto", stockWarehouse.Id));
        await db.SaveChangesAsync(cancellationToken);
        if (product.TaxProfileId is not null) await db.Entry(product).Reference(item => item.TaxProfile).LoadAsync(cancellationToken);
        if (product.ProductCategoryId is not null)
        {
            await db.Entry(product).Reference(item => item.ProductCategory).LoadAsync(cancellationToken);
            await db.Entry(product.ProductCategory!).Reference(item => item.ParentCategory).LoadAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return product;
    }

    public async Task<Product> UpdateProductAsync(Guid productId, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId, cancellationToken)
            ?? throw new DomainException("El producto no existe en esta empresa.");
        if (product.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de guardar.");
        if (request.TaxProfileId is { } taxProfileId && !await db.TaxProfiles.AnyAsync(item => item.Id == taxProfileId && item.IsActive, cancellationToken))
            throw new DomainException("El perfil de impuesto seleccionado no existe o está inactivo en esta empresa.");
        var category = request.Category;
        if (request.ProductCategoryId is { } selectedCategoryId)
        {
            var selectedCategory = await db.ProductCategories.Include(item => item.ParentCategory)
                .SingleOrDefaultAsync(item => item.Id == selectedCategoryId && item.IsActive, cancellationToken)
                ?? throw new DomainException("El grupo o subgrupo seleccionado no existe o está inactivo.");
            category = selectedCategory.DisplayPath;
        }
        product.UpdateCatalog(request.Sku, request.Name, category, request.UnitPrice, request.Barcode, request.TaxRateOverride,
            request.TaxProfileId, request.ImageUrl, request.ProductCategoryId);
        if (await db.Products.AnyAsync(item => item.Id != productId
            && (item.Sku == product.Sku || (product.Barcode != null && item.Barcode == product.Barcode)), cancellationToken))
            throw new DomainException("Ya existe un producto con ese SKU o código de barras.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de guardar."); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo actualizar el producto {ProductId} por una clave única duplicada.", productId);
            throw new DomainException("Ya existe un producto con ese SKU o código de barras.");
        }
        if (product.TaxProfileId is not null) await db.Entry(product).Reference(item => item.TaxProfile).LoadAsync(cancellationToken);
        if (product.ProductCategoryId is not null)
        {
            await db.Entry(product).Reference(item => item.ProductCategory).LoadAsync(cancellationToken);
            await db.Entry(product.ProductCategory!).Reference(item => item.ParentCategory).LoadAsync(cancellationToken);
        }
        return product;
    }

    public async Task<Product> SetProductActiveAsync(Guid productId, SetProductActiveRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId, cancellationToken)
            ?? throw new DomainException("El producto no existe en esta empresa.");
        if (product.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de actualizar su estado.");
        if (request.IsActive && product.TaxProfileId is { } taxProfileId
            && !await db.TaxProfiles.AnyAsync(item => item.Id == taxProfileId && item.IsActive, cancellationToken))
            throw new DomainException("Activa o cambia el perfil de impuesto del producto antes de reactivarlo.");
        if (request.IsActive) product.Reactivate(); else product.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de actualizar su estado."); }
        return product;
    }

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
