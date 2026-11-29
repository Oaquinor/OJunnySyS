using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfStoreRepository
{
    public async Task<Product> CreateProductAsync(string sku, string name, string category, decimal unitPrice, int stock, string? barcode, decimal? taxRateOverride = null, decimal? initialUnitCost = null, Guid? taxProfileId = null, string? imageUrl = null, Guid? initialWarehouseId = null, Guid? productCategoryId = null, CancellationToken cancellationToken = default)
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
            productCategory = await db.ProductCategories.Include(x => x.ParentCategory).SingleOrDefaultAsync(x => x.Id == selectedCategoryId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El grupo o subgrupo seleccionado no existe o está inactivo.");
            category = productCategory.DisplayPath;
        }
        var product = new Product(tenantId, sku, name, category, unitPrice, stock, barcode, taxRateOverride, initialUnitCost, taxProfileId, imageUrl, productCategory?.Id);
        if (await db.Products.AnyAsync(x => x.Sku == product.Sku || (product.Barcode != null && x.Barcode == product.Barcode), cancellationToken))
            throw new DomainException("Ya existe un producto con ese SKU o código de barras.");
        var warehouses = await db.Warehouses.Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync(cancellationToken);
        var mainWarehouse = warehouses.SingleOrDefault(x => x.Code == "MAIN") ?? throw new DomainException("Configura el almacén principal antes de crear productos.");
        var stockWarehouse = initialWarehouseId is { } selectedWarehouseId
            ? warehouses.SingleOrDefault(x => x.Id == selectedWarehouseId) ?? throw new DomainException("El almacén inicial no existe o está inactivo en esta empresa.")
            : mainWarehouse;
        db.Products.Add(product);
        foreach (var warehouse in warehouses)
            db.WarehouseStocks.Add(new WarehouseStock(tenantId, warehouse.Id, product.Id, warehouse.Id == stockWarehouse.Id ? stock : 0));
        if (stock > 0) db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.StockAdjustment, stock, stock, "Existencias iniciales del producto", stockWarehouse.Id));
        await db.SaveChangesAsync(cancellationToken);
        if (product.TaxProfileId is not null) await db.Entry(product).Reference(x => x.TaxProfile).LoadAsync(cancellationToken);
        if (product.ProductCategoryId is not null) { await db.Entry(product).Reference(x => x.ProductCategory).LoadAsync(cancellationToken); await db.Entry(product.ProductCategory!).Reference(x => x.ParentCategory).LoadAsync(cancellationToken); }
        await transaction.CommitAsync(cancellationToken);
        return product;
    }

    public async Task<Product> UpdateProductAsync(Guid productId, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw new DomainException("El producto no existe en esta empresa.");
        if (product.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de guardar.");
        if (request.TaxProfileId is { } taxProfileId && !await db.TaxProfiles.AnyAsync(x => x.Id == taxProfileId && x.IsActive, cancellationToken))
            throw new DomainException("El perfil de impuesto seleccionado no existe o está inactivo en esta empresa.");
        var category = request.Category;
        if (request.ProductCategoryId is { } selectedCategoryId)
        {
            var selectedCategory = await db.ProductCategories.Include(x => x.ParentCategory).SingleOrDefaultAsync(x => x.Id == selectedCategoryId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El grupo o subgrupo seleccionado no existe o está inactivo.");
            category = selectedCategory.DisplayPath;
        }
        product.UpdateCatalog(request.Sku, request.Name, category, request.UnitPrice, request.Barcode, request.TaxRateOverride, request.TaxProfileId, request.ImageUrl, request.ProductCategoryId);
        if (await db.Products.AnyAsync(x => x.Id != productId && (x.Sku == product.Sku || (product.Barcode != null && x.Barcode == product.Barcode)), cancellationToken))
            throw new DomainException("Ya existe un producto con ese SKU o código de barras.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de guardar."); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo actualizar el producto {ProductId} por una clave única duplicada.", productId);
            throw new DomainException("Ya existe un producto con ese SKU o código de barras.");
        }
        if (product.TaxProfileId is not null) await db.Entry(product).Reference(x => x.TaxProfile).LoadAsync(cancellationToken);
        if (product.ProductCategoryId is not null) { await db.Entry(product).Reference(x => x.ProductCategory).LoadAsync(cancellationToken); await db.Entry(product.ProductCategory!).Reference(x => x.ParentCategory).LoadAsync(cancellationToken); }
        return product;
    }

    public async Task<Product> SetProductActiveAsync(Guid productId, SetProductActiveRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw new DomainException("El producto no existe en esta empresa.");
        if (product.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de actualizar su estado.");
        if (request.IsActive && product.TaxProfileId is { } taxProfileId && !await db.TaxProfiles.AnyAsync(x => x.Id == taxProfileId && x.IsActive, cancellationToken))
            throw new DomainException("Activa o cambia el perfil de impuesto del producto antes de reactivarlo.");
        if (request.IsActive) product.Reactivate(); else product.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de actualizar su estado."); }
        return product;
    }
}
