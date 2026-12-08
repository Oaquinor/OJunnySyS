using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Abstractions;

public interface ISalesInvoiceRepository
{
    Task<SalesInvoiceDraftDto> CancelDraftAsync(Guid id, long expectedRevision, Guid actorId, CancellationToken ct = default);
    Task<SalesInvoiceDraftDto> SaveDraftAsync(Guid? id, SaveSalesInvoiceDraftRequest request, Guid actorId, CancellationToken ct = default);
    Task<PagedResult<SalesInvoiceDraftDto>> GetDraftsAsync(int page, int pageSize, Guid actorId, CancellationToken ct = default, SalesInvoiceDraftStatus status = SalesInvoiceDraftStatus.Draft);
    Task<SalesInvoiceDraftDto?> GetDraftAsync(Guid id, Guid actorId, CancellationToken ct = default);
    Task<SalesInvoicePreview> PrepareAsync(PrepareSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default);
    Task<Sale> IssueAsync(IssueSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default);
}
