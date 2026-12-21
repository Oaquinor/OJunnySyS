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
    public async Task<IReadOnlyList<ProductStockSnapshot>> GetReplenishmentCandidatesAsync(Guid warehouseId, int target, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("Selecciona un almacén activo de esta empresa.");

        var requestedProducts = db.PurchaseRequests.Where(x => x.WarehouseId == warehouseId
            && (x.Status == PurchaseRequestStatus.Draft || x.Status == PurchaseRequestStatus.PendingApproval
                || x.Status == PurchaseRequestStatus.Approved)).SelectMany(x => x.Lines).Select(x => x.ProductId);
        var candidates = from product in db.Products.AsNoTracking()
                         join stock in db.WarehouseStocks.Where(x => x.WarehouseId == warehouseId)
                            on product.Id equals stock.ProductId into balances
                         from stock in balances.DefaultIfEmpty()
                         join rule in db.ReplenishmentMinimums.Where(x => x.WarehouseId == warehouseId)
                            on product.Id equals rule.ProductId into rules
                         from rule in rules.DefaultIfEmpty()
                         let threshold = (decimal?)rule.Minimum ?? target
                         let quantity = (decimal?)stock.Quantity ?? 0m
                         where product.IsActive && (stock != null || rule != null)
                             && threshold > 0 && quantity < threshold && !requestedProducts.Contains(product.Id)
                         orderby quantity, product.Name, product.Id
                         select new { Product = product, Quantity = quantity, Minimum = threshold };
        var rows = await candidates.Take(20).ToListAsync(cancellationToken);
        return rows.Select(x => new ProductStockSnapshot(x.Product, x.Quantity) { Minimum = x.Minimum }).ToArray();
    }

    public async Task<IReadOnlyList<Product>> SearchProductsAsync(string? query, bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var products = ProductCatalogQueries.Filter(db.Products.AsNoTracking().WithTaxProfile(), query, includeInactive);
        return await products.OrderBy(x => x.Name).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductStockSnapshot>> SearchProductsInWarehouseAsync(string? query, Guid warehouseId, Guid? priceListId = null, CancellationToken cancellationToken = default, bool inStockOnly = false)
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
        if (inStockOnly) products = products.Where(item => item.Quantity > 0);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            products = products.Where(item => item.Product.Name.Contains(term) || item.Product.Sku.Contains(term)
                || (item.Product.Barcode != null && item.Product.Barcode.Contains(term))
                || (item.Product.VariantFamily != null && item.Product.VariantFamily.Contains(term))
                || (item.Product.VariantLabel != null && item.Product.VariantLabel.Contains(term)));
        }
        var page = await products.OrderBy(item => item.Product.Name).ThenBy(item => item.Product.Id).Take(100)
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
        Guid? initialWarehouseId = null, Guid? productCategoryId = null, CancellationToken cancellationToken = default,
        string? variantFamily = null, string? variantLabel = null)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        await TenantPlanLimitQueries.EnsureProductCapacityAsync(db, tenantId, 1, cancellationToken);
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
            initialUnitCost, taxProfileId, imageUrl, productCategory?.Id, variantFamily, variantLabel);
        if (await db.Products.AnyAsync(item => item.Sku == product.Sku || (product.Barcode != null && item.Barcode == product.Barcode)
            || (product.VariantFamily != null && item.VariantFamily == product.VariantFamily && item.VariantLabel == product.VariantLabel), cancellationToken))
            throw new DomainException("Ya existe un producto con ese SKU, código de barras o combinación de variante.");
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
            request.TaxProfileId, request.ImageUrl, request.ProductCategoryId, request.VariantFamily, request.VariantLabel);
        if (await db.Products.AnyAsync(item => item.Id != productId
            && (item.Sku == product.Sku || (product.Barcode != null && item.Barcode == product.Barcode)
                || (product.VariantFamily != null && item.VariantFamily == product.VariantFamily && item.VariantLabel == product.VariantLabel)), cancellationToken))
            throw new DomainException("Ya existe un producto con ese SKU, código de barras o combinación de variante.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El producto cambió en otra sesión. Recarga el catálogo antes de guardar."); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo actualizar el producto {ProductId} por una clave única duplicada.", productId);
            throw new DomainException("Ya existe un producto con ese SKU, código de barras o combinación de variante.");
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

    public async Task<ProductImportPreview> PreviewProductImportAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await BuildProductImportPreviewAsync(db, rows, cancellationToken);
    }

    public async Task<ProductImportResult> ImportProductsAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken cancellationToken = default)
    {
        if (rows.Count is 0 or > 500) throw new DomainException("La importación debe incluir entre 1 y 500 productos.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");

        var preview = await BuildProductImportPreviewAsync(db, rows, cancellationToken);
        if (preview.Issues.Count > 0)
            throw new DomainException(string.Join(" ", preview.Issues.Take(8).Select(x => $"Línea {x.SourceLine}: {x.Message}")));

        var importSkus = rows.Select(r => r.Sku.Trim().ToUpperInvariant()).Distinct().ToArray();
        var existingImportSkus = await db.Products.AsNoTracking().Where(x => importSkus.Contains(x.Sku)).Select(x => x.Sku).ToListAsync(cancellationToken);
        var existingImportSkuSet = existingImportSkus.ToHashSet(StringComparer.Ordinal);
        var requestedNewProducts = importSkus.Count(sku => !existingImportSkuSet.Contains(sku));
        await TenantPlanLimitQueries.EnsureProductCapacityAsync(db, tenantId, requestedNewProducts, cancellationToken);

        var skuMap = await db.Products.Where(x => importSkus.Contains(x.Sku))
            .ToDictionaryAsync(x => x.Sku, StringComparer.Ordinal, cancellationToken);
        var categories = await db.ProductCategories.Include(x => x.ParentCategory).ToListAsync(cancellationToken);
        var warehouses = await db.Warehouses.Where(x => x.IsActive).ToListAsync(cancellationToken);
        if (warehouses.Count == 0) throw new DomainException("Configura un almacén activo antes de importar productos.");
        var created = 0; var updated = 0;
        foreach (var row in rows.OrderBy(x => x.SourceLine))
        {
            var category = ResolveImportCategory(row.Group, row.Subgroup, tenantId, categories, db);
            var displayCategory = string.IsNullOrWhiteSpace(row.Subgroup) ? category.Name : $"{category.ParentCategory?.Name ?? row.Group.Trim()} / {category.Name}";
            if (skuMap.TryGetValue(row.Sku.Trim().ToUpperInvariant(), out var product))
            {
                var taxRateOverride = row.TaxRateOverride ?? product.TaxRateOverride;
                var taxProfileId = row.TaxRateOverride is null ? product.TaxProfileId : null;
                product.UpdateCatalog(row.Sku, row.Name, displayCategory, row.UnitPrice, row.Barcode, taxRateOverride,
                    taxProfileId, product.ImageUrl, category.Id, row.VariantFamily ?? product.VariantFamily, row.VariantLabel ?? product.VariantLabel);
                updated++;
            }
            else
            {
                product = new Product(tenantId, row.Sku, row.Name, displayCategory, row.UnitPrice, 0, row.Barcode,
                    row.TaxRateOverride, null, null, null, category.Id, row.VariantFamily, row.VariantLabel);
                db.Products.Add(product);
                foreach (var warehouse in warehouses) db.WarehouseStocks.Add(new WarehouseStock(tenantId, warehouse.Id, product.Id, 0));
                skuMap.Add(product.Sku, product);
                created++;
            }
        }

        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "La importación de productos fue revertida por una clave duplicada.");
            throw new DomainException("La importación se canceló porque el SKU o código de barras ya existe. Actualiza la vista previa e inténtalo otra vez.");
        }
        await transaction.CommitAsync(cancellationToken);
        return new ProductImportResult(created, updated);
    }

    private static async Task<ProductImportPreview> BuildProductImportPreviewAsync(StoreDbContext db,
        IReadOnlyList<ProductImportRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count > 500) throw new DomainException("El límite es de 500 productos por importación.");
        var issues = new List<ProductImportIssue>();
        var duplicateSkus = rows.GroupBy(x => x.Sku.Trim(), StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1)
            .Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var duplicateBarcodes = rows.Where(x => !string.IsNullOrWhiteSpace(x.Barcode)).GroupBy(x => x.Barcode!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var duplicateVariants = rows.Where(x => !string.IsNullOrWhiteSpace(x.VariantFamily) && !string.IsNullOrWhiteSpace(x.VariantLabel))
            .GroupBy(x => VariantKey(x.VariantFamily!, x.VariantLabel!), StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var skus = rows.Select(x => x.Sku.Trim().ToUpperInvariant()).Where(x => x.Length > 0).Distinct().ToArray();
        var barcodes = rows.Select(x => x.Barcode?.Trim()).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToArray();
        var families = rows.Select(x => x.VariantFamily?.Trim()).Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var variantLabels = rows.Select(x => x.VariantLabel?.Trim()).Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var matches = await db.Products.AsNoTracking().Where(x => skus.Contains(x.Sku) || (x.Barcode != null && barcodes.Contains(x.Barcode))
                || (x.VariantFamily != null && families.Contains(x.VariantFamily) && x.VariantLabel != null && variantLabels.Contains(x.VariantLabel)))
            .Select(x => new { x.Sku, x.Barcode, x.VariantFamily, x.VariantLabel }).ToListAsync(cancellationToken);
        var existingBySku = matches.ToDictionary(x => x.Sku, StringComparer.OrdinalIgnoreCase);
        var existingByBarcode = matches.Where(x => x.Barcode is not null).ToDictionary(x => x.Barcode!, StringComparer.OrdinalIgnoreCase);
        var existingByVariant = matches.Where(x => x.VariantFamily is not null && x.VariantLabel is not null)
            .ToDictionary(x => VariantKey(x.VariantFamily!, x.VariantLabel!), StringComparer.OrdinalIgnoreCase);
        var resultRows = new List<ProductImportRowPreview>(rows.Count);
        foreach (var row in rows)
        {
            var rowErrors = new List<string>();
            if (row.Sku.Trim().Length is 0 or > 40) rowErrors.Add("El SKU es obligatorio y admite hasta 40 caracteres.");
            if (row.Name.Trim().Length is 0 or > 160) rowErrors.Add("El nombre es obligatorio y admite hasta 160 caracteres.");
            if (row.UnitPrice is < 0 or > 999999999999.99m) rowErrors.Add("El precio debe estar entre 0 y 999,999,999,999.99.");
            else if (row.UnitPrice != decimal.Round(row.UnitPrice, 2)) rowErrors.Add("El precio admite hasta dos decimales.");
            if (row.Barcode?.Trim().Length > 64) rowErrors.Add("El código de barras admite hasta 64 caracteres.");
            if ((string.IsNullOrWhiteSpace(row.VariantFamily)) != (string.IsNullOrWhiteSpace(row.VariantLabel))) rowErrors.Add("La familia y la descripción de variante deben indicarse juntas.");
            if (row.VariantFamily?.Trim().Length > 120) rowErrors.Add("La familia de variantes admite hasta 120 caracteres.");
            if (row.VariantLabel?.Trim().Length > 160) rowErrors.Add("La descripción de variante admite hasta 160 caracteres.");
            if (row.TaxRateOverride is < 0 or > 1) rowErrors.Add("El impuesto debe estar entre 0 y 100 %.");
            else if (row.TaxRateOverride is { } taxRate && taxRate != decimal.Round(taxRate, 4)) rowErrors.Add("El impuesto admite hasta dos decimales porcentuales.");
            if (row.Group.Trim().Length is < 2 or > 80 || row.Group.Contains(" / ", StringComparison.Ordinal)) rowErrors.Add("El grupo debe tener entre 2 y 80 caracteres y no incluir « / ».");
            if (row.Subgroup?.Trim().Length > 80 || row.Subgroup?.Contains(" / ", StringComparison.Ordinal) == true) rowErrors.Add("El subgrupo admite hasta 80 caracteres y no puede incluir « / ».");
            if (($"{row.Group.Trim()}{(string.IsNullOrWhiteSpace(row.Subgroup) ? "" : $" / {row.Subgroup.Trim()}")}").Length > 80) rowErrors.Add("La ruta completa del grupo y subgrupo no puede superar 80 caracteres.");
            if (duplicateSkus.Contains(row.Sku.Trim())) rowErrors.Add("El SKU está repetido en el archivo.");
            if (row.Barcode is { Length: > 0 } barcode && duplicateBarcodes.Contains(barcode.Trim())) rowErrors.Add("El código de barras está repetido en el archivo.");
            if (row.Barcode is { Length: > 0 } checkedBarcode && existingByBarcode.TryGetValue(checkedBarcode.Trim(), out var barcodeOwner)
                && !barcodeOwner.Sku.Equals(row.Sku.Trim(), StringComparison.OrdinalIgnoreCase))
                rowErrors.Add("El código de barras ya pertenece a otro SKU en esta empresa.");
            if (row.VariantFamily is { Length: > 0 } family && row.VariantLabel is { Length: > 0 } label)
            {
                var key = VariantKey(family, label);
                if (duplicateVariants.Contains(key)) rowErrors.Add("La combinación de familia y variante está repetida en el archivo.");
                if (existingByVariant.TryGetValue(key, out var variantOwner) && !variantOwner.Sku.Equals(row.Sku.Trim(), StringComparison.OrdinalIgnoreCase))
                    rowErrors.Add("La combinación de familia y variante ya pertenece a otro SKU en esta empresa.");
            }
            var categoryValidation = ValidateImportCategory(row.Group, row.Subgroup);
            if (categoryValidation is not null) rowErrors.Add(categoryValidation);
            if (rowErrors.Count > 0)
                issues.AddRange(rowErrors.Select(message => new ProductImportIssue(row.SourceLine, row.Sku, row.Name, message)));
            resultRows.Add(new ProductImportRowPreview(row.SourceLine, row.Sku, row.Name,
                string.IsNullOrWhiteSpace(row.Subgroup) ? row.Group : $"{row.Group} / {row.Subgroup}", row.UnitPrice,
                existingBySku.ContainsKey(row.Sku.Trim()) ? "Actualizar" : "Crear", rowErrors));
        }
        return new ProductImportPreview(rows.Count, resultRows.Count(x => x.Action == "Crear" && x.Errors.Count == 0),
            resultRows.Count(x => x.Action == "Actualizar" && x.Errors.Count == 0), resultRows, issues);
    }

    private static string VariantKey(string family, string label) => $"{family.Trim()}\u001f{label.Trim()}";

    private static string? ValidateImportCategory(string groupName, string? subgroupName)
    {
        try
        {
            _ = new ProductCategory(Guid.NewGuid(), groupName);
            if (!string.IsNullOrWhiteSpace(subgroupName)) _ = new ProductCategory(Guid.NewGuid(), subgroupName, Guid.NewGuid());
            return null;
        }
        catch (DomainException ex) { return ex.Message; }
    }

    private static ProductCategory ResolveImportCategory(string groupName, string? subgroupName, Guid tenantId,
        List<ProductCategory> categories, StoreDbContext db)
    {
        var group = categories.FirstOrDefault(x => x.ParentCategoryId is null && x.Name.Equals(groupName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (group is null)
        {
            group = new ProductCategory(tenantId, groupName);
            categories.Add(group); db.ProductCategories.Add(group);
        }
        else if (!group.IsActive) group.Reactivate();
        if (string.IsNullOrWhiteSpace(subgroupName)) return group;
        var subgroup = categories.FirstOrDefault(x => x.ParentCategoryId == group.Id && x.Name.Equals(subgroupName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (subgroup is null)
        {
            subgroup = new ProductCategory(tenantId, subgroupName, group.Id);
            categories.Add(subgroup); db.ProductCategories.Add(subgroup);
        }
        else if (!subgroup.IsActive) subgroup.Reactivate();
        return subgroup;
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
        var units = await active.SumAsync(x => (decimal?)x.StockOnHand, cancellationToken) ?? 0m;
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
