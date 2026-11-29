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
    public async Task<IReadOnlyList<Product>> SearchProductsAsync(string? query, bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        IQueryable<Product> products = db.Products.AsNoTracking().Include(x => x.TaxProfile);
        if (!includeInactive) products = products.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query)) products = products.Where(x => x.Name.Contains(query) || x.Sku.Contains(query) || (x.Barcode != null && x.Barcode.Contains(query)));
        return await products.OrderBy(x => x.Name).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetProductsPageAsync(string? query, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var products = FilterProducts(db.Products.AsNoTracking().Include(x => x.TaxProfile), query, includeInactive);
        return await products.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 100)).Take(Math.Clamp(pageSize, 1, 100))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountProductsAsync(string? query, bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await FilterProducts(db.Products.AsNoTracking(), query, includeInactive).CountAsync(cancellationToken);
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

    private static IQueryable<Product> FilterProducts(IQueryable<Product> products, string? query, bool includeInactive)
    {
        if (!includeInactive) products = products.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            products = products.Where(x => x.Name.Contains(term) || x.Sku.Contains(term) || (x.Barcode != null && x.Barcode.Contains(term)));
        }
        return products;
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

    public async Task<IReadOnlyList<ProductStockSnapshot>> SearchProductsInWarehouseAsync(string? query, Guid warehouseId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("El almacén del terminal no existe o está inactivo.");
        var products = from stock in db.WarehouseStocks.AsNoTracking()
                       join product in db.Products.AsNoTracking() on new { stock.TenantId, stock.ProductId } equals new { product.TenantId, ProductId = product.Id }
                       where stock.WarehouseId == warehouseId && product.IsActive
                       select new { Product = product, stock.Quantity };
        if (!string.IsNullOrWhiteSpace(query))
            products = products.Where(x => x.Product.Name.Contains(query) || x.Product.Sku.Contains(query) || (x.Product.Barcode != null && x.Product.Barcode.Contains(query)));
        return await products.OrderBy(x => x.Product.Name).Take(100)
            .Select(x => new ProductStockSnapshot(x.Product, x.Quantity)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await FilterCustomers(db.Customers.AsNoTracking(), query).OrderBy(x => x.FirstName).ThenBy(x => x.LastName).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Customer>> GetCustomersPageAsync(string? query, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var size = Math.Clamp(pageSize, 1, 100);
        return await FilterCustomers(db.Customers.AsNoTracking(), query).OrderBy(x => x.FirstName).ThenBy(x => x.LastName).ThenBy(x => x.Id)
            .Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<int> CountCustomersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await FilterCustomers(db.Customers.AsNoTracking(), query).CountAsync(cancellationToken);
    }

    private static IQueryable<Customer> FilterCustomers(IQueryable<Customer> customers, string? query)
    {
        customers = customers.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            customers = customers.Where(x => x.FirstName.Contains(term) || x.LastName.Contains(term)
                || (x.FirstName + " " + x.LastName).Contains(term) || x.Email.Contains(term)
                || x.Phone.Contains(term) || (x.Company != null && x.Company.Contains(term)));
        }
        return customers;
    }

    public async Task<Customer?> GetCustomerAsync(Guid customerId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken);
    }

    public async Task<IReadOnlyList<Sale>> GetCustomerSalesAsync(Guid customerId, int count = 100, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Sales.AsNoTracking().Where(x => x.CustomerId == customerId)
            .Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 200)).ToListAsync(cancellationToken);
    }

    public async Task<CustomerStatementData> GetCustomerStatementDataAsync(Guid customerId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var sales = db.Sales.AsNoTracking().Where(x => x.CustomerId == customerId && x.Status == SaleStatus.Completed);
        var openingDebits = await sales.Where(x => x.CreatedAtUtc < startUtc).SumAsync(x => (decimal?)x.Total, cancellationToken) ?? 0m;
        var openingSalePayments = await (from payment in db.SalePayments.AsNoTracking()
                                         join sale in sales on new { payment.TenantId, SaleId = payment.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                         where payment.CreatedAtUtc < startUtc
                                         select (decimal?)payment.Amount).SumAsync(cancellationToken) ?? 0m;
        var openingReceipts = await (from receipt in db.CustomerReceipts.AsNoTracking()
                                     join sale in sales on new { receipt.TenantId, SaleId = receipt.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                     where receipt.CreatedAtUtc < startUtc
                                     select (decimal?)receipt.Amount).SumAsync(cancellationToken) ?? 0m;
        var openingReturns = await (from creditNote in db.SaleReturns.AsNoTracking()
                                    join sale in sales on new { creditNote.TenantId, SaleId = creditNote.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                    where creditNote.CreatedAtUtc < startUtc
                                    select (decimal?)creditNote.Total).SumAsync(cancellationToken) ?? 0m;
        var opening = decimal.Round(openingDebits - openingSalePayments - openingReceipts - openingReturns, 2, MidpointRounding.AwayFromZero);

        var invoiceRows = await sales.Where(x => x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc)
            .Select(x => new { x.Id, x.Number, x.CreatedAtUtc, x.DueDate, x.Total, x.PaymentMethod })
            .ToListAsync(cancellationToken);
        var salePaymentRows = await (from payment in db.SalePayments.AsNoTracking()
                                     join sale in sales on new { payment.TenantId, SaleId = payment.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                     where payment.CreatedAtUtc >= startUtc && payment.CreatedAtUtc < endUtc
                                     select new { SaleId = sale.Id, sale.Number, payment.CreatedAtUtc, payment.Amount, payment.MethodName })
            .ToListAsync(cancellationToken);
        var receiptRows = await (from receipt in db.CustomerReceipts.AsNoTracking()
                                 join sale in sales on new { receipt.TenantId, SaleId = receipt.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                 where receipt.CreatedAtUtc >= startUtc && receipt.CreatedAtUtc < endUtc
                                 select new { SaleId = sale.Id, sale.Number, receipt.CreatedAtUtc, receipt.Amount, receipt.MethodName, receipt.Reference })
            .ToListAsync(cancellationToken);
        var creditNoteRows = await (from creditNote in db.SaleReturns.AsNoTracking()
                                    join sale in sales on new { creditNote.TenantId, SaleId = creditNote.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
                                    where creditNote.CreatedAtUtc >= startUtc && creditNote.CreatedAtUtc < endUtc
                                    select new { SaleId = sale.Id, creditNote.Number, creditNote.CreatedAtUtc, creditNote.Total })
            .ToListAsync(cancellationToken);
        var movements = new List<CustomerStatementMovement>(invoiceRows.Count + salePaymentRows.Count + receiptRows.Count + creditNoteRows.Count);
        movements.AddRange(invoiceRows.Select(x => new CustomerStatementMovement(x.Id, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Sale, x.PaymentMethod == PaymentMethod.Credit ? "Venta a crédito" : "Venta", x.DueDate, x.Total, 0m)));
        movements.AddRange(salePaymentRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Payment, $"Cobro · {x.MethodName}", null, 0m, x.Amount)));
        movements.AddRange(receiptRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.Payment, $"Abono · {x.MethodName}{(string.IsNullOrWhiteSpace(x.Reference) ? "" : $" · {x.Reference}")}", null, 0m, x.Amount)));
        movements.AddRange(creditNoteRows.Select(x => new CustomerStatementMovement(x.SaleId, x.CreatedAtUtc, x.Number,
            CustomerStatementEntryType.CreditNote, "Nota de crédito por devolución", null, 0m, x.Total)));
        return new CustomerStatementData(opening, movements);
    }

    public async Task<IReadOnlyList<Sale>> GetRecentSalesAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Sales.AsNoTracking().Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 100)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Sale>> GetSalesInPeriodAsync(DateTimeOffset from, DateTimeOffset to, Guid? warehouseId = null, Guid? sellerUserId = null, string? documentNumber = null, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = db.Sales.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).ThenInclude(x => x.Lines)
            .Where(x => (x.CreatedAtUtc >= from && x.CreatedAtUtc < to) || x.Returns.Any(credit => credit.CreatedAtUtc >= from && credit.CreatedAtUtc < to));
        if (warehouseId is { } warehouse) query = query.Where(x => x.WarehouseId == warehouse);
        if (sellerUserId is { } seller) query = query.Where(x => x.SellerUserId == seller);
        if (!string.IsNullOrWhiteSpace(documentNumber))
        {
            var term = documentNumber.Trim();
            query = query.Where(x => x.Number.Contains(term) || x.Returns.Any(credit => credit.Number.Contains(term)));
        }
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<Customer> CreateCustomerAsync(string firstName, string lastName, string email, string phone, string? company, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var customer = new Customer(tenantId, firstName, lastName, email, phone, company);
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (await db.Customers.AnyAsync(x => x.Email == customer.Email, cancellationToken))
            throw new DomainException("Ya existe un cliente con ese correo.");
        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);
        return customer;
    }

    public async Task<Customer> UpdateCustomerAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El cliente no existe o está inactivo.");
        if (customer.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo.");
        customer.UpdateContact(request.FirstName, request.LastName, request.Email, request.Phone, request.Company);
        if (await db.Customers.AnyAsync(x => x.Id != customerId && x.Email == customer.Email, cancellationToken))
            throw new DomainException("Ya existe un cliente con ese correo.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo."); }
        return customer;
    }

    public async Task<Customer> DeactivateCustomerAsync(Guid customerId, long expectedRevision, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El cliente no existe o ya está inactivo.");
        if (customer.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo.");
        customer.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El cliente fue modificado por otra persona. Recarga la lista y vuelve a intentarlo."); }
        return customer;
    }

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

    public async Task<InventoryTransferResult> TransferInventoryAsync(InventoryTransferRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ProductId == Guid.Empty || request.SourceWarehouseId == Guid.Empty || request.DestinationWarehouseId == Guid.Empty || request.SourceWarehouseId == request.DestinationWarehouseId)
            throw new DomainException("Selecciona un producto y dos almacenes distintos.");
        if (request.Quantity <= 0) throw new DomainException("La cantidad a trasladar debe ser mayor que cero.");
        if (request.Reference?.Trim().Length > 100) throw new DomainException("La referencia del traslado no puede superar 100 caracteres.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {request.ProductId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El producto no existe o está inactivo.");
        var warehouseIds = new[] { request.SourceWarehouseId, request.DestinationWarehouseId }.Order().ToArray();
        foreach (var warehouseId in warehouseIds)
            if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
                throw new DomainException("Los dos almacenes deben existir y estar activos en esta empresa.");
        var stocks = new Dictionary<Guid, WarehouseStock>();
        foreach (var warehouseId in warehouseIds)
            stocks[warehouseId] = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {warehouseId} AND ProductId = {product.Id} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("No existe el saldo del producto en uno de los almacenes.");
        var source = stocks[request.SourceWarehouseId];
        var destination = stocks[request.DestinationWarehouseId];
        source.Adjust(-request.Quantity);
        destination.Adjust(request.Quantity);
        var reference = string.IsNullOrWhiteSpace(request.Reference) ? $"TR-{Guid.NewGuid():N}" : request.Reference.Trim();
        db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.TransferOut, -request.Quantity, source.Quantity, reference, request.SourceWarehouseId));
        db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.TransferIn, request.Quantity, destination.Quantity, reference, request.DestinationWarehouseId));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InventoryTransferResult(reference, request.Quantity, product.Id, request.SourceWarehouseId, source.Quantity, request.DestinationWarehouseId, destination.Quantity);
    }

    public async Task<IReadOnlyList<InventoryAdjustmentDto>> GetInventoryAdjustmentsAsync(int count = 100, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.InventoryAdjustments.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 500))
            .Select(x => new InventoryAdjustmentDto(x.Id, x.Number, x.CreatedAtUtc, x.ProductId, x.ProductSku, x.ProductName,
                x.WarehouseId, x.WarehouseName, x.ActorUserId, x.ActorName, x.QuantityDelta, x.BalanceBefore, x.BalanceAfter,
                x.UnitCost, x.ValuationAmount, x.Reason, x.CounterAccountId, x.CounterAccountCode, x.CounterAccountName, x.JournalEntryNumber))
            .ToListAsync(cancellationToken);
    }

    public async Task<InventoryAdjustmentDto> AdjustInventoryAsync(InventoryAdjustmentRequest request, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.IdempotencyKey == Guid.Empty || request.ProductId == Guid.Empty || request.WarehouseId == Guid.Empty || request.CounterAccountId == Guid.Empty)
            throw new DomainException("Selecciona un producto, almacén, cuenta y clave de operación válidos.");
        if (request.CountedQuantity is { } countedQuantity)
        {
            if (countedQuantity < 0 || request.QuantityDelta != 0 || request.UnitCost is not null)
                throw new DomainException("El conteo físico debe indicar una cantidad no negativa sin delta ni costo manual.");
        }
        else
        {
            if (request.QuantityDelta == 0 || request.QuantityDelta == int.MinValue)
                throw new DomainException("La cantidad del ajuste debe ser distinta de cero.");
            if (request.QuantityDelta > 0 && request.UnitCost is null or < 0 or > 9999999999.9999m)
                throw new DomainException("Indica un costo unitario válido para aumentar existencias.");
            if (request.QuantityDelta < 0 && request.UnitCost is not null)
                throw new DomainException("Al disminuir existencias se usa el costo promedio actual del producto.");
        }
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 3 or > 240)
            throw new DomainException("Explica el motivo del ajuste con entre 3 y 240 caracteres.");

        var tenantId = tenantContext.GetRequiredTenantId();
        var today = DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime);
        var reason = request.Reason.Trim();
        var adjustmentUnitCost = request.UnitCost is { } requestedUnitCost
            ? decimal.Round(requestedUnitCost, 4, MidpointRounding.AwayFromZero)
            : (decimal?)null;
        var fingerprintPayload = string.Join('|', request.ProductId.ToString("N"), request.WarehouseId.ToString("N"),
            request.CountedQuantity is { } requestedCount ? $"count:{requestedCount.ToString(CultureInfo.InvariantCulture)}" : $"delta:{request.QuantityDelta.ToString(CultureInfo.InvariantCulture)}",
            adjustmentUnitCost?.ToString("0.0000", CultureInfo.InvariantCulture) ?? "avg",
            request.CounterAccountId.ToString("N"), reason);
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintPayload)));

        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var prior = await db.InventoryAdjustments.SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (prior is not null)
        {
            if (!string.Equals(prior.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                throw new DomainException("La clave de operación ya se usó con otros datos de ajuste.");
            await transaction.CommitAsync(cancellationToken);
            return ToInventoryAdjustmentDto(prior);
        }

        var actor = await db.Users.FromSqlInterpolated($"SELECT * FROM AspNetUsers WHERE Id = {actorUserId} AND TenantId = {tenantId} AND (LockoutEnd IS NULL OR LockoutEnd <= UTC_TIMESTAMP()) FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El usuario que registra el ajuste no está activo en esta empresa.");
        var product = await db.Products.FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {request.ProductId} AND TenantId = {tenantId} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El producto no existe o está inactivo en esta empresa.");
        var warehouse = await db.Warehouses.SingleOrDefaultAsync(x => x.Id == request.WarehouseId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El almacén no existe o está inactivo en esta empresa.");
        var stock = await db.WarehouseStocks.FromSqlInterpolated($"SELECT * FROM WarehouseStocks WHERE TenantId = {tenantId} AND WarehouseId = {warehouse.Id} AND ProductId = {product.Id} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("No hay un saldo inicializado para este producto y almacén.");
        var counterAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == request.CounterAccountId && x.IsActive, cancellationToken)
            ?? throw new DomainException("La cuenta de contrapartida no existe o está inactiva en esta empresa.");
        var balanceBefore = stock.Quantity;
        var quantityDelta = request.CountedQuantity is { } physicalCount ? checked(physicalCount - balanceBefore) : request.QuantityDelta;
        var isIncrease = quantityDelta > 0;
        if (quantityDelta == 0 && request.CountedQuantity is null)
            throw new DomainException("La cantidad del ajuste debe ser distinta de cero.");
        if (isIncrease && counterAccount.Type is not (AccountType.Revenue or AccountType.Equity))
            throw new DomainException("Un sobrante de inventario debe reconocerse contra una cuenta de ingreso u otro resultado.");
        if (quantityDelta < 0 && counterAccount.Type is not (AccountType.Expense or AccountType.Equity))
            throw new DomainException("Una pérdida de inventario debe reconocerse contra una cuenta de gasto u otro resultado.");

        var inventoryAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "1200" && x.IsActive && x.Type == AccountType.Asset, cancellationToken)
            ?? throw new DomainException("Activa la cuenta de inventario 1200 antes de contabilizar ajustes.");
        var uncostedRemoved = quantityDelta >= 0 ? 0 : Math.Min(product.UncostedQuantity, -quantityDelta);
        var costedQuantity = quantityDelta > 0 && (request.CountedQuantity is not null ? product.UnitCost > 0 : request.UnitCost.GetValueOrDefault() > 0)
            ? quantityDelta
            : quantityDelta < 0 ? -quantityDelta - uncostedRemoved : 0;
        var unitCost = request.CountedQuantity is not null || quantityDelta < 0 ? product.UnitCost : adjustmentUnitCost!.Value;
        var valuationAmount = decimal.Round(unitCost * costedQuantity, 2, MidpointRounding.AwayFromZero);
        if (valuationAmount > 999999999999.99m) throw new DomainException("La valoración del ajuste supera el límite contable permitido.");
        if (quantityDelta != 0)
        {
            product.ApplyInventoryAdjustment(quantityDelta,
                quantityDelta < 0 ? null : request.CountedQuantity is not null ? unitCost : adjustmentUnitCost);
            stock.Adjust(quantityDelta);
        }

        var numberPrefix = $"IA-{today:yyyyMMdd}-";
        var number = numberPrefix + $"{(await db.InventoryAdjustments.CountAsync(x => x.Number.StartsWith(numberPrefix), cancellationToken) + 1):0000}";
        string? journalEntryNumber = null;
        if (valuationAmount > 0m)
        {
            var nextEntry = await db.JournalEntries.CountAsync(x => x.EntryDate == today, cancellationToken) + 1;
            journalEntryNumber = $"JE-{today:yyyyMMdd}-{nextEntry:0000}";
        }
        var adjustment = new InventoryAdjustment(tenantId, number, request.IdempotencyKey, fingerprint,
            product.Id, product.Sku, product.Name, warehouse.Id, warehouse.Name, actor.Id, actor.DisplayName,
            quantityDelta, balanceBefore, stock.Quantity, unitCost, valuationAmount, reason,
            counterAccount.Id, counterAccount.Code, counterAccount.Name, journalEntryNumber, request.CountedQuantity);
        db.InventoryAdjustments.Add(adjustment);
        if (quantityDelta != 0)
            db.InventoryMovements.Add(new InventoryMovement(tenantId, product.Id, InventoryMovementType.StockAdjustment,
                quantityDelta, stock.Quantity, number, warehouse.Id));

        if (journalEntryNumber is not null)
        {
            var memo = $"{number} · {product.Sku} · {reason}";
            var inventoryDebit = isIncrease ? valuationAmount : 0m;
            var inventoryCredit = isIncrease ? 0m : valuationAmount;
            var counterDebit = isIncrease ? 0m : valuationAmount;
            var counterCredit = isIncrease ? valuationAmount : 0m;
            var lines = new[]
            {
                new JournalEntryLine(tenantId, inventoryAccount.Id, inventoryAccount.Code, inventoryAccount.Name, inventoryDebit, inventoryCredit, memo),
                new JournalEntryLine(tenantId, counterAccount.Id, counterAccount.Code, counterAccount.Name, counterDebit, counterCredit, memo)
            };
            db.JournalEntries.Add(new JournalEntry(tenantId, journalEntryNumber, today,
                $"Ajuste de inventario {number}", actor.Id, lines, "INVENTORYADJUSTMENT", adjustment.Id));
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToInventoryAdjustmentDto(adjustment);
    }

    private static InventoryAdjustmentDto ToInventoryAdjustmentDto(InventoryAdjustment x) => new(x.Id, x.Number, x.CreatedAtUtc,
        x.ProductId, x.ProductSku, x.ProductName, x.WarehouseId, x.WarehouseName, x.ActorUserId, x.ActorName,
        x.QuantityDelta, x.BalanceBefore, x.BalanceAfter, x.UnitCost, x.ValuationAmount, x.Reason,
        x.CounterAccountId, x.CounterAccountCode, x.CounterAccountName, x.JournalEntryNumber, x.CountedQuantity);


}
