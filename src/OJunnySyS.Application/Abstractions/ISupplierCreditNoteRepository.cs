using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Abstractions;

public interface ISupplierCreditNoteRepository
{
    Task<PagedResult<SupplierCreditNote>> GetPageAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierInvoiceReturnableLineDto>> GetReturnableLinesAsync(Guid supplierInvoiceId, CancellationToken cancellationToken = default);
    Task<SupplierCreditNote> RegisterAsync(CreateSupplierCreditNoteRequest request, Guid actorId, DateOnly today, CancellationToken cancellationToken = default);
}
