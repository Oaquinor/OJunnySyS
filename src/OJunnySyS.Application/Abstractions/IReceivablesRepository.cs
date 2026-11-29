using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Abstractions;

public interface IReceivablesRepository
{
    Task<ReceivablesAgingPageData> GetOpenReceivablesPageAsync(DateOnly asOfDate, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<Sale> RecordCustomerReceiptAsync(Guid saleId, Guid actorId, CustomerReceiptRequest request, CancellationToken cancellationToken = default);
}
