using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Services;

public sealed class PurchaseRequestService(IPurchaseRequestRepository repository, IBusinessClock clock)
{
    public async Task<PagedResult<PurchaseRequestDto>> GetPageAsync(string? search, PurchaseRequestStatus? status,
        int page, int pageSize = 25, CancellationToken ct = default)
    {
        var result = await repository.GetPageAsync(search, status, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
        return new PagedResult<PurchaseRequestDto>(result.Items.Select(Map).ToArray(), result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<PurchaseRequestDto> CreateAsync(CreatePurchaseRequest request, Guid actorId, CancellationToken ct = default) =>
        Map(await repository.CreateAsync(request, actorId, DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime), ct));

    public async Task<PurchaseRequestDto> SubmitAsync(Guid id, long expectedRevision, CancellationToken ct = default) =>
        Map(await repository.SubmitAsync(id, expectedRevision, ct));

    public async Task<PurchaseRequestDto> ApproveAsync(Guid id, Guid actorId, PurchaseRequestDecisionRequest request, CancellationToken ct = default) =>
        Map(await repository.ApproveAsync(id, actorId, request, clock.UtcNow, ct));

    public async Task<PurchaseRequestDto> RejectAsync(Guid id, Guid actorId, PurchaseRequestDecisionRequest request, CancellationToken ct = default) =>
        Map(await repository.RejectAsync(id, actorId, request, clock.UtcNow, ct));

    public async Task<PurchaseRequestDto> CancelAsync(Guid id, long expectedRevision, CancellationToken ct = default) =>
        Map(await repository.CancelAsync(id, expectedRevision, ct));

    public async Task<PurchaseRequestDto> ConvertToOrderAsync(Guid id, ConvertPurchaseRequestRequest request, CancellationToken ct = default) =>
        Map(await repository.ConvertToOrderAsync(id, request, DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime), ct));

    private static PurchaseRequestDto Map(PurchaseRequest request) => new(request.Id, request.Number, request.RequestedByUserId,
        request.WarehouseId, request.NeededBy, request.Justification, request.Status, request.DecidedByUserId,
        request.DecidedAtUtc, request.DecisionNote, request.PurchaseOrderId, request.Revision, request.CreatedAtUtc,
        request.Lines.OrderBy(x => x.CreatedAtUtc).Select(x => new PurchaseRequestLineDto(x.Id, x.ProductId, x.Sku,
            x.ProductName, x.Quantity, x.EstimatedUnitCost)).ToArray());
}
