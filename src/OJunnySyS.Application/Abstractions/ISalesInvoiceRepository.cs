using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Abstractions;

public interface ISalesInvoiceRepository
{
    Task<SalesInvoicePreview> PrepareAsync(PrepareSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default);
    Task<Sale> IssueAsync(IssueSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default);
}
