using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Abstractions;

public interface IPurchaseRequestRepository
{
    Task<PagedResult<PurchaseRequest>> GetPageAsync(string? search, PurchaseRequestStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PurchaseRequest> CreateAsync(CreatePurchaseRequest request, Guid actorId, DateOnly today, CancellationToken cancellationToken = default);
    Task<PurchaseRequest> SubmitAsync(Guid id, long expectedRevision, CancellationToken cancellationToken = default);
    Task<PurchaseRequest> ApproveAsync(Guid id, Guid approverId, PurchaseRequestDecisionRequest request, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<PurchaseRequest> RejectAsync(Guid id, Guid approverId, PurchaseRequestDecisionRequest request, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<PurchaseRequest> CancelAsync(Guid id, long expectedRevision, CancellationToken cancellationToken = default);
    Task<PurchaseRequest> ConvertToOrderAsync(Guid id, ConvertPurchaseRequestRequest request, DateOnly today, CancellationToken cancellationToken = default);
}
