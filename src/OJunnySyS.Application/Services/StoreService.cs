using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;

namespace OJunnySyS.Application.Services;

public sealed class StoreService(IStoreRepository repository, IBusinessClock clock)
{
    public async Task<IReadOnlyList<ProductDto>> SearchProductsAsync(string? query, bool includeInactive = false, CancellationToken ct = default) =>
        (await repository.SearchProductsAsync(query, includeInactive, ct)).Select(Map).ToArray();

    public async Task<PagedResult<ProductDto>> GetProductsPageAsync(string? query, bool includeInactive, int page, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await repository.CountProductsAsync(query, includeInactive, ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var products = await repository.GetProductsPageAsync(query, includeInactive, page, pageSize, ct);
        return new PagedResult<ProductDto>(products.Select(Map).ToArray(), page, pageSize, total);
    }

    public Task<ProductCatalogSummaryDto> GetProductCatalogSummaryAsync(CancellationToken ct = default) =>
        repository.GetProductCatalogSummaryAsync(ProductCatalogPolicy.LowStockThreshold, ct);

    public Task<InventoryValuationDto> GetInventoryValuationAsync(CancellationToken ct = default) => repository.GetInventoryValuationAsync(ct);
    public Task<IReadOnlyList<InventoryAdjustmentDto>> GetInventoryAdjustmentsAsync(int count = 100, CancellationToken ct = default) => repository.GetInventoryAdjustmentsAsync(count, ct);
    public Task<InventoryAdjustmentDto> AdjustInventoryAsync(InventoryAdjustmentRequest request, Guid actorUserId, CancellationToken ct = default) => repository.AdjustInventoryAsync(request, actorUserId, ct);

    public async Task<IReadOnlyList<ProductDto>> SearchProductsInWarehouseAsync(string? query, Guid warehouseId, CancellationToken ct = default) =>
        (await repository.SearchProductsInWarehouseAsync(query, warehouseId, ct))
            .Select(x => Map(x.Product) with { StockOnHand = x.WarehouseStock }).ToArray();

    public async Task<IReadOnlyList<CustomerDto>> SearchCustomersAsync(string? query, CancellationToken ct = default) =>
        (await repository.SearchCustomersAsync(query, ct)).Select(Map).ToArray();

    public async Task<PagedResult<CustomerDto>> GetCustomersPageAsync(string? query, int page, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await repository.CountCustomersAsync(query, ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var customers = await repository.GetCustomersPageAsync(query, page, pageSize, ct);
        return new PagedResult<CustomerDto>(customers.Select(Map).ToArray(), page, pageSize, total);
    }

    public async Task<CustomerDto?> GetCustomerAsync(Guid id, CancellationToken ct = default)
    {
        var customer = await repository.GetCustomerAsync(id, ct);
        return customer is null ? null : Map(customer);
    }

    public async Task<IReadOnlyList<SaleDto>> GetCustomerSalesAsync(Guid customerId, int count = 100, CancellationToken ct = default) =>
        (await repository.GetCustomerSalesAsync(customerId, count, ct)).Select(Map).ToArray();

    public async Task<IReadOnlyList<SaleDto>> GetRecentSalesAsync(int count, CancellationToken ct = default) =>
        (await repository.GetRecentSalesAsync(count, ct)).Select(Map).ToArray();

    public async Task<SalesReport> GetSalesReportAsync(DateOnly from, DateOnly to, Guid? warehouseId = null, Guid? sellerUserId = null, string? documentNumber = null, CancellationToken ct = default)
    {
        if (from > to) throw new OJunnySyS.Domain.Common.DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        if (to.DayNumber - from.DayNumber > 365) throw new OJunnySyS.Domain.Common.DomainException("El período máximo del informe es de 366 días.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        if (documentNumber?.Trim().Length > 64) throw new OJunnySyS.Domain.Common.DomainException("La búsqueda por numeración no puede superar 64 caracteres.");
        var sales = await repository.GetSalesInPeriodAsync(startUtc, endUtc, warehouseId, sellerUserId, documentNumber, ct);
        return SalesReportBuilder.Build(from, to, startUtc, endUtc, sales, clock);
    }

    public async Task<CustomerStatementReport> GetCustomerStatementAsync(Guid customerId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (customerId == Guid.Empty) throw new OJunnySyS.Domain.Common.DomainException("Selecciona un cliente para generar el estado de cuenta.");
        if (from > to) throw new OJunnySyS.Domain.Common.DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        if (to.DayNumber - from.DayNumber > 365) throw new OJunnySyS.Domain.Common.DomainException("El período máximo del estado de cuenta es de 366 días.");
        var customer = await repository.GetCustomerAsync(customerId, ct)
            ?? throw new OJunnySyS.Domain.Common.DomainException("El cliente no existe en la empresa activa.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        var data = await repository.GetCustomerStatementDataAsync(customerId, startUtc, endUtc, ct);
        return CustomerStatementBuilder.Build(customerId, customer.FullName, from, to, data);
    }

    public async Task<CustomerDto> CreateCustomerAsync(string firstName, string lastName, string email, string phone, string? company, CancellationToken ct = default)
    {
        var customer = await repository.CreateCustomerAsync(firstName, lastName, email, phone, company, ct);
        return Map(customer);
    }

    public async Task<CustomerDto> UpdateCustomerAsync(Guid id, UpdateCustomerRequest request, CancellationToken ct = default) =>
        Map(await repository.UpdateCustomerAsync(id, request, ct));

    public async Task<CustomerDto> DeactivateCustomerAsync(Guid id, long expectedRevision, CancellationToken ct = default) =>
        Map(await repository.DeactivateCustomerAsync(id, expectedRevision, ct));

    public async Task<ProductDto> CreateProductAsync(string sku, string name, string category, decimal unitPrice, int stock, string? barcode, decimal? taxRateOverride = null, decimal? initialUnitCost = null, Guid? taxProfileId = null, string? imageUrl = null, Guid? initialWarehouseId = null, Guid? productCategoryId = null, CancellationToken ct = default)
    {
        var product = await repository.CreateProductAsync(sku, name, category, unitPrice, stock, barcode, taxRateOverride, initialUnitCost, taxProfileId, imageUrl, initialWarehouseId, productCategoryId, ct);
        return Map(product);
    }

    public async Task<ProductDto> UpdateProductAsync(Guid id, UpdateProductRequest request, CancellationToken ct = default) =>
        Map(await repository.UpdateProductAsync(id, request, ct));

    public async Task<ProductDto> SetProductActiveAsync(Guid id, SetProductActiveRequest request, CancellationToken ct = default) =>
        Map(await repository.SetProductActiveAsync(id, request, ct));

    public Task<InventoryTransferResult> TransferInventoryAsync(InventoryTransferRequest request, CancellationToken ct = default) =>
        repository.TransferInventoryAsync(request, ct);

    public async Task<SaleDto> CheckoutAsync(CheckoutRequest request, Guid cashierUserId, CancellationToken ct = default)
    {
        var sale = await repository.CheckoutAsync(request, cashierUserId, ct);
        return Map(sale);
    }

    public Task<CashSessionDto?> GetCurrentCashSessionAsync(string registerCode = "MAIN", CancellationToken ct = default) => repository.GetCurrentCashSessionAsync(registerCode, ct);
    public Task<IReadOnlyList<CashSessionDto>> GetRecentCashSessionsAsync(int count = 10, CancellationToken ct = default) => repository.GetRecentCashSessionsAsync(count, ct);
    public async Task<CashSessionReport> GetCashSessionReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (from > to || to.DayNumber - from.DayNumber > 365) throw new OJunnySyS.Domain.Common.DomainException("El período del informe debe ser válido y no superar 366 días.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        var sessions = await repository.GetCashSessionsInPeriodAsync(startUtc, endUtc, ct);
        return new CashSessionReport(from, to, sessions.Count, sessions.Count(x => x.Status == CashSessionStatus.Open),
            sessions.Sum(x => x.CashSales), sessions.Sum(x => x.CashIn), sessions.Sum(x => x.CashOut),
            sessions.Where(x => x.CountedCash.HasValue).Sum(x => x.Difference ?? 0m), sessions);
    }
    public Task<CashSessionDto> OpenCashSessionAsync(Guid userId, OpenCashSessionRequest request, CancellationToken ct = default) => repository.OpenCashSessionAsync(userId, request, ct);
    public Task<CashSessionDto> RecordCashMovementAsync(Guid sessionId, Guid userId, CashMovementRequest request, CancellationToken ct = default) => repository.RecordCashMovementAsync(sessionId, userId, request, ct);
    public Task<CashSessionDto> CloseCashSessionAsync(Guid sessionId, Guid userId, CloseCashSessionRequest request, CancellationToken ct = default) => repository.CloseCashSessionAsync(sessionId, userId, request, ct);
    public Task<SaleReceiptDto?> GetSaleReceiptAsync(Guid saleId, CancellationToken ct = default) => repository.GetSaleReceiptAsync(saleId, ct);

    public async Task<IReadOnlyList<SupplierDto>> SearchSuppliersAsync(string? query, CancellationToken ct = default) =>
        (await repository.SearchSuppliersAsync(query, ct)).Select(Map).ToArray();

    public async Task<PagedResult<SupplierDto>> GetSuppliersPageAsync(string? query, bool includeInactive, int page, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await repository.CountSuppliersAsync(query, includeInactive, ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var suppliers = await repository.GetSuppliersPageAsync(query, includeInactive, page, pageSize, ct);
        return new PagedResult<SupplierDto>(suppliers.Select(Map).ToArray(), page, pageSize, total);
    }

    public Task<SupplierCatalogSummaryDto> GetSupplierCatalogSummaryAsync(CancellationToken ct = default) =>
        repository.GetSupplierCatalogSummaryAsync(ct);

    public async Task<SupplierDto> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken ct = default)
    {
        var supplier = await repository.CreateSupplierAsync(request, ct);
        return Map(supplier);
    }

    public async Task<SupplierDto> UpdateSupplierAsync(Guid id, UpdateSupplierRequest request, CancellationToken ct = default) => Map(await repository.UpdateSupplierAsync(id, request, ct));
    public async Task<SupplierDto> DeactivateSupplierAsync(Guid id, long expectedRevision, CancellationToken ct = default) => Map(await repository.DeactivateSupplierAsync(id, expectedRevision, ct));
    public async Task<SupplierDto> SetSupplierActiveAsync(Guid id, SetSupplierActiveRequest request, CancellationToken ct = default) => Map(await repository.SetSupplierActiveAsync(id, request, ct));

    public async Task<PurchaseOrderCatalogPage> GetPurchaseOrdersPageAsync(string? search = null, PurchaseStatus? status = null, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await repository.GetPurchaseOrdersPageAsync(search, status, page, pageSize, ct);
        return new PurchaseOrderCatalogPage(result.Items.Select(Map).ToArray(), result.TotalItems, result.Page, result.PageSize,
            result.OpenOrders, result.PendingUnits, result.OutstandingBalance);
    }

    public async Task<PurchaseOrderDto> CreatePurchaseOrderAsync(CreatePurchaseOrderRequest request, CancellationToken ct = default) =>
        Map(await repository.CreatePurchaseOrderAsync(request, ct));

    public async Task<PurchaseOrderDto> ReceivePurchaseOrderAsync(Guid id, Guid actorId, ReceivePurchaseOrderRequest request, CancellationToken ct = default) =>
        Map(await repository.ReceivePurchaseOrderAsync(id, actorId, request, ct));

    public async Task<PurchaseOrderDto> RecordSupplierPaymentAsync(Guid id, Guid actorId, CreateSupplierPaymentRequest request, CancellationToken ct = default) =>
        Map(await repository.RecordSupplierPaymentAsync(id, actorId, request, ct));

    public async Task<PurchaseOrderDto> CancelPurchaseOrderAsync(Guid id, CancellationToken ct = default) => Map(await repository.CancelPurchaseOrderAsync(id, ct));

    public Task<PayablesAgingReport> GetPayablesAgingAsync(DateOnly? asOfDate = null, CancellationToken ct = default) =>
        GetPayablesAgingPageAsync(asOfDate, page: 1, pageSize: 100, ct);

    public async Task<PayablesAgingReport> GetPayablesAgingPageAsync(DateOnly? asOfDate, int page, int pageSize = 25, CancellationToken ct = default)
    {
        var asOf = asOfDate ?? DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var pageData = await repository.GetOpenPayablesPageAsync(asOf, page, pageSize, ct);
        var summary = pageData.Summary;
        page = pageData.Page;
        var items = pageData.Items.Select(item =>
        {
            var daysPastDue = item.DueDate is { } due ? Math.Max(0, asOf.DayNumber - due.DayNumber) : 0;
            var bucket = item.DueDate is null ? PayableAgingBucket.NoDueDate
                : daysPastDue == 0 ? PayableAgingBucket.Current
                : daysPastDue <= 30 ? PayableAgingBucket.Days1To30
                : daysPastDue <= 60 ? PayableAgingBucket.Days31To60
                : daysPastDue <= 90 ? PayableAgingBucket.Days61To90
                : PayableAgingBucket.Over90Days;
            return new PayableAgingLineDto(item.PurchaseOrderId, item.Number, item.SupplierName, item.Reference, item.DueDate,
                item.Total, item.AmountPaid, item.BalanceDue, daysPastDue, bucket);
        }).ToArray();
        return new PayablesAgingReport(asOf, summary.OpenItems, summary.TotalBalance, summary.Bands, items, page, pageData.PageSize);
    }

    public async Task<ReceivablesAgingReport> GetReceivablesAgingAsync(DateOnly? asOfDate = null, CancellationToken ct = default)
    {
        var asOf = asOfDate ?? DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        var invoices = await repository.GetOpenReceivablesAsync(ct);
        var items = invoices.Where(x => x.BalanceDue > 0).Select(x => new ReceivableDto(x.Id, x.Number, x.CustomerId!.Value,
            x.CustomerName, x.DueDate, x.CreatedAtUtc, x.Total, x.AmountPaid, x.BalanceDue)).ToArray();
        var bands = new[] { "Vigente", "1–30 días", "31–60 días", "61–90 días", "Más de 90 días" }.Select(label =>
        {
            var group = items.Where(x => AgingLabel(x.DueDate, asOf) == label).ToArray();
            return new ReceivableAgingBucketDto(label, group.Length, group.Sum(x => x.BalanceDue));
        }).ToArray();
        return new ReceivablesAgingReport(asOf, items.Length, items.Sum(x => x.BalanceDue), bands,
            items.OrderBy(x => x.DueDate).ThenByDescending(x => x.BalanceDue).Take(500).ToArray());
    }

    public async Task<SaleDto> RecordCustomerReceiptAsync(Guid saleId, Guid actorId, CustomerReceiptRequest request, CancellationToken ct = default) =>
        Map(await repository.RecordCustomerReceiptAsync(saleId, actorId, request, ct));

    public async Task<SaleDto> ReturnSaleAsync(Guid saleId, Guid actorId, CreateSaleReturnRequest request, CancellationToken ct = default) =>
        Map(await repository.ReturnSaleAsync(saleId, actorId, request, ct));

    private static string AgingLabel(DateOnly? dueDate, DateOnly asOf)
    {
        var days = dueDate is { } due ? Math.Max(0, asOf.DayNumber - due.DayNumber) : 0;
        return days == 0 ? "Vigente" : days <= 30 ? "1–30 días" : days <= 60 ? "31–60 días" : days <= 90 ? "61–90 días" : "Más de 90 días";
    }

    public async Task<DashboardSummary> GetDashboardAsync(CancellationToken ct = default)
    {
        var (startUtc, endUtc) = clock.CurrentBusinessDayUtc;
        var sales = await repository.GetSalesInPeriodAsync(startUtc, endUtc, cancellationToken: ct);
        var products = await repository.SearchProductsAsync(null, cancellationToken: ct);
        var customers = await repository.SearchCustomersAsync(null, ct);
        var issuedToday = sales.Where(x => x.Status == SaleStatus.Completed && x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc).ToArray();
        var returnsToday = sales.SelectMany(x => x.Returns).Where(x => x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc).Sum(x => x.Total);
        return new DashboardSummary(issuedToday.Sum(x => x.Total) - returnsToday, issuedToday.Length, customers.Count, products.Count(x => x.StockOnHand <= 5), (await repository.GetRecentSalesAsync(6, ct)).Select(Map).ToArray());
    }

    private static ProductDto Map(Product product) => new(product.Id, product.Sku, product.Name, product.Category, product.UnitPrice, product.StockOnHand,
        product.Barcode, product.IsActive, product.Revision, product.TaxRateOverride, product.TaxProfileId, product.TaxProfile?.Name, product.TaxProfile?.Rate, product.ImageUrl, product.ProductCategoryId);
    private static CustomerDto Map(Customer customer) => new(customer.Id, customer.FullName, customer.Email, customer.Phone, customer.Company, customer.LifetimeValue, customer.Revision, customer.FirstName, customer.LastName, customer.CreatedAtUtc);
    private static SaleDto Map(Sale sale) => new(sale.Id, sale.Number, sale.CustomerName, sale.Subtotal, sale.TaxAmount, sale.Total, sale.PaymentMethod, sale.CreatedAtUtc, sale.Status,
        sale.Payments.Count == 0 ? (sale.PaymentMethod == PaymentMethod.Credit ? "Crédito" : null) : string.Join(" + ", sale.Payments.Select(x => x.MethodName).Distinct()), sale.SellerName,
        sale.DueDate, sale.AmountPaid, sale.BalanceDue);
    private static SupplierDto Map(Supplier supplier) => new(supplier.Id, supplier.Name, supplier.TaxIdentifier, supplier.Email, supplier.Phone, supplier.Notes, supplier.Revision, supplier.IsActive);
    private static PurchaseOrderDto Map(PurchaseOrder order) => new(order.Id, order.Number, order.SupplierName, order.Reference, order.DueDate, order.Status, order.Total, order.AmountPaid, order.BalanceDue, order.CreatedAtUtc,
        order.Lines.Select(x => new PurchaseLineDto(x.Id, x.ProductId, x.Sku, x.ProductName, x.Quantity, x.ReceivedQuantity, x.UnitCost, x.LineTotal, x.TaxRate, x.TaxAmount)).ToArray(),
        order.Payments.OrderByDescending(x => x.CreatedAtUtc).Select(x => new SupplierPaymentDto(x.Id, x.IdempotencyKey, x.Amount, x.Method, x.Reference, x.PaidByUserId, x.CreatedAtUtc)).ToArray(), order.WarehouseId, order.Subtotal, order.TaxAmount);
}
