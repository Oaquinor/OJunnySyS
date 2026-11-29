using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Abstractions;

public interface ISupplierInvoiceRepository
{
    Task<PagedResult<SupplierInvoice>> GetPageAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PurchaseOrderInvoiceableLineDto>> GetInvoiceableLinesAsync(Guid purchaseOrderId, CancellationToken cancellationToken = default);
    Task<SupplierInvoice> RegisterAsync(CreateSupplierInvoiceRequest request, Guid actorId, DateOnly today, CancellationToken cancellationToken = default);
}
