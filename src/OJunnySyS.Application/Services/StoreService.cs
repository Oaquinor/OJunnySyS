using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;

namespace OJunnySyS.Application.Services;

public sealed class StoreService(ISalesRepository salesRepository, ICashSessionRepository cashSessionRepository, IPurchaseOrderRepository purchaseOrderRepository, IReceivablesRepository receivablesRepository, IProductCatalogRepository productCatalogRepository, ICustomerRepository customerRepository, IBusinessClock clock)
{
    public async Task<IReadOnlyList<SaleDto>> GetRecentSalesAsync(int count, CancellationToken ct = default) =>
        (await salesRepository.GetRecentSalesAsync(count, ct)).Select(SaleDtoMapper.ToDto).ToArray();

    public async Task<PagedResult<SaleDto>> GetSalesPageAsync(string? search, SaleStatus? status, int page, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        if (search?.Trim().Length > 100) throw new OJunnySyS.Domain.Common.DomainException("La búsqueda de ventas no puede superar 100 caracteres.");
        var result = await salesRepository.GetPageAsync(search, status, page, pageSize, ct);
        return new PagedResult<SaleDto>(result.Items.Select(SaleDtoMapper.ToDto).ToArray(), result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<SalesReport> GetSalesReportAsync(DateOnly from, DateOnly to, Guid? warehouseId = null, Guid? sellerUserId = null, string? documentNumber = null, CancellationToken ct = default)
    {
        if (from > to) throw new OJunnySyS.Domain.Common.DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        if (to.DayNumber - from.DayNumber > 365) throw new OJunnySyS.Domain.Common.DomainException("El período máximo del informe es de 366 días.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        if (documentNumber?.Trim().Length > 64) throw new OJunnySyS.Domain.Common.DomainException("La búsqueda por numeración no puede superar 64 caracteres.");
        var source = await salesRepository.GetSalesReportSourceAsync(startUtc, endUtc, warehouseId, sellerUserId, documentNumber, ct);
        return SalesReportBuilder.Build(from, to, startUtc, endUtc, source.Sales, clock, source.AppliedAdvances);
    }

    public async Task<ProductProfitabilityReportDto> GetProductProfitabilityReportAsync(DateOnly from, DateOnly to,
        Guid? warehouseId = null, CancellationToken ct = default)
    {
        if (from > to) throw new OJunnySyS.Domain.Common.DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        if (to.DayNumber - from.DayNumber > 365) throw new OJunnySyS.Domain.Common.DomainException("El período máximo del informe es de 366 días.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        var sales = await salesRepository.GetSalesInPeriodAsync(startUtc, endUtc, warehouseId, cancellationToken: ct);
        return ProductProfitabilityReportBuilder.Build(from, to, startUtc, endUtc, sales);
    }

    public async Task<SaleDto> CheckoutAsync(CheckoutRequest request, Guid cashierUserId, CancellationToken ct = default)
    {
        var sale = await salesRepository.CheckoutAsync(request, cashierUserId, ct);
        return SaleDtoMapper.ToDto(sale);
    }

    public Task<CashSessionDto?> GetCurrentCashSessionAsync(string registerCode = "MAIN", CancellationToken ct = default) => cashSessionRepository.GetCurrentCashSessionAsync(registerCode, ct);
    public Task<IReadOnlyList<CashSessionDto>> GetRecentCashSessionsAsync(int count = 10, CancellationToken ct = default) => cashSessionRepository.GetRecentCashSessionsAsync(count, ct);
    public async Task<CashSessionReport> GetCashSessionReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (from > to || to.DayNumber - from.DayNumber > 365) throw new OJunnySyS.Domain.Common.DomainException("El período del informe debe ser válido y no superar 366 días.");
        var (startUtc, endUtc) = clock.GetUtcRange(from, to);
        var sessions = await cashSessionRepository.GetCashSessionsInPeriodAsync(startUtc, endUtc, ct);
        return new CashSessionReport(from, to, sessions.Count, sessions.Count(x => x.Status == CashSessionStatus.Open),
            sessions.Sum(x => x.CashSales), sessions.Sum(x => x.CashIn), sessions.Sum(x => x.CashOut),
            sessions.Where(x => x.CountedCash.HasValue).Sum(x => x.Difference ?? 0m), sessions);
    }
    public Task<CashSessionDto> OpenCashSessionAsync(Guid userId, OpenCashSessionRequest request, CancellationToken ct = default) => cashSessionRepository.OpenCashSessionAsync(userId, request, ct);
    public Task<CashSessionDto> RecordCashMovementAsync(Guid sessionId, Guid userId, CashMovementRequest request, CancellationToken ct = default) => cashSessionRepository.RecordCashMovementAsync(sessionId, userId, request, ct);
    public Task<CashSessionDto> CloseCashSessionAsync(Guid sessionId, Guid userId, CloseCashSessionRequest request, CancellationToken ct = default) => cashSessionRepository.CloseCashSessionAsync(sessionId, userId, request, ct);
    public Task<SaleReceiptDto?> GetSaleReceiptAsync(Guid saleId, CancellationToken ct = default) => salesRepository.GetSaleReceiptAsync(saleId, ct);

    public async Task<PurchaseOrderCatalogPage> GetPurchaseOrdersPageAsync(string? search = null, PurchaseStatus? status = null, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await purchaseOrderRepository.GetPurchaseOrdersPageAsync(search, status, page, pageSize, ct);
        return new PurchaseOrderCatalogPage(result.Items.Select(Map).ToArray(), result.TotalItems, result.Page, result.PageSize,
            result.OpenOrders, result.PendingUnits, result.OutstandingBalance);
    }

    public async Task<PurchaseOrderDto?> GetPurchaseOrderAsync(Guid id, CancellationToken ct = default) =>
        await purchaseOrderRepository.GetByIdAsync(id, ct) is { } order ? Map(order) : null;

    public async Task<PurchaseOrderDto> CreatePurchaseOrderAsync(CreatePurchaseOrderRequest request, CancellationToken ct = default) =>
        Map(await purchaseOrderRepository.CreatePurchaseOrderAsync(request, ct));

    public async Task<PurchaseOrderDto> ReceivePurchaseOrderAsync(Guid id, Guid actorId, ReceivePurchaseOrderRequest request, CancellationToken ct = default) =>
        Map(await purchaseOrderRepository.ReceivePurchaseOrderAsync(id, actorId, request, ct));

    public async Task<PurchaseOrderDto> RecordSupplierPaymentAsync(Guid id, Guid actorId, CreateSupplierPaymentRequest request, CancellationToken ct = default) =>
        Map(await purchaseOrderRepository.RecordSupplierPaymentAsync(id, actorId, request, ct));

    public async Task<PurchaseOrderDto> CancelPurchaseOrderAsync(Guid id, CancellationToken ct = default) => Map(await purchaseOrderRepository.CancelPurchaseOrderAsync(id, ct));

    public async Task<SaleDto> RecordCustomerReceiptAsync(Guid saleId, Guid actorId, CustomerReceiptRequest request, CancellationToken ct = default) =>
        SaleDtoMapper.ToDto(await receivablesRepository.RecordCustomerReceiptAsync(saleId, actorId, request, ct));

    public async Task<SaleDto> ReturnSaleAsync(Guid saleId, Guid actorId, CreateSaleReturnRequest request, CancellationToken ct = default) =>
        SaleDtoMapper.ToDto(await salesRepository.ReturnSaleAsync(saleId, actorId, request, ct));

    public async Task<DashboardSummary> GetDashboardAsync(CancellationToken ct = default)
    {
        var (startUtc, endUtc) = clock.CurrentBusinessDayUtc;
        var sales = await salesRepository.GetSalesInPeriodAsync(startUtc, endUtc, cancellationToken: ct);
        var productSummary = await productCatalogRepository.GetProductCatalogSummaryAsync(ProductCatalogPolicy.LowStockThreshold, ct);
        var activeCustomers = await customerRepository.CountCustomersAsync(null, ct);
        var issuedToday = sales.Where(x => x.Status == SaleStatus.Completed && x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc).ToArray();
        var returnsToday = sales.SelectMany(x => x.Returns).Where(x => x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc).Sum(x => x.Total);
        return new DashboardSummary(issuedToday.Sum(x => x.Total) - returnsToday, issuedToday.Length, activeCustomers,
            productSummary.LowStockProducts, (await salesRepository.GetRecentSalesAsync(6, ct)).Select(SaleDtoMapper.ToDto).ToArray());
    }

    private static PurchaseOrderDto Map(PurchaseOrder order) => new(order.Id, order.Number, order.SupplierName, order.Reference, order.DueDate, order.Status, order.Total, order.AmountPaid, order.BalanceDue, order.CreatedAtUtc,
        order.Lines.Select(x => new PurchaseLineDto(x.Id, x.ProductId, x.Sku, x.ProductName, x.Quantity, x.ReceivedQuantity, x.UnitCost, x.LineTotal, x.TaxRate, x.TaxAmount)).ToArray(),
        order.Payments.OrderByDescending(x => x.CreatedAtUtc).Select(x => new SupplierPaymentDto(x.Id, x.IdempotencyKey, x.Amount, x.Method, x.Reference, x.PaidByUserId, x.CreatedAtUtc)).ToArray(), order.WarehouseId, order.Subtotal, order.TaxAmount, order.PurchaseRequestId);
}
