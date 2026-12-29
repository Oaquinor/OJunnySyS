using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Abstractions;

public sealed record SalesReportSource(IReadOnlyList<Sale> Sales, IReadOnlyDictionary<Guid, decimal> AppliedAdvances);

public interface ISalesRepository
{
    Task<IReadOnlyList<Sale>> GetRecentSalesAsync(int count, CancellationToken cancellationToken = default);
    Task<PagedResult<Sale>> GetPageAsync(string? search, SaleStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Sale>> GetSalesInPeriodAsync(DateTimeOffset from, DateTimeOffset to, Guid? warehouseId = null, Guid? sellerUserId = null, string? documentNumber = null, CancellationToken cancellationToken = default);
    Task<SalesReportSource> GetSalesReportSourceAsync(DateTimeOffset from, DateTimeOffset to, Guid? warehouseId = null, Guid? sellerUserId = null, string? documentNumber = null, CancellationToken cancellationToken = default);
    Task<Sale> CheckoutAsync(CheckoutRequest request, Guid cashierUserId, CancellationToken cancellationToken = default);
    Task<SaleReceiptDto?> GetSaleReceiptAsync(Guid saleId, CancellationToken cancellationToken = default);
    Task<Sale> ReturnSaleAsync(Guid saleId, Guid actorId, CreateSaleReturnRequest request, CancellationToken cancellationToken = default);
}
