using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

public sealed class InventoryOperationsService(IInventoryOperationsRepository repository)
{
    public Task<InventoryTransferResult> TransferAsync(InventoryTransferRequest request, CancellationToken cancellationToken = default) =>
        repository.TransferInventoryAsync(request, cancellationToken);

    public Task<IReadOnlyList<InventoryAdjustmentDto>> GetAdjustmentsAsync(int count = 100, CancellationToken cancellationToken = default) =>
        repository.GetInventoryAdjustmentsAsync(count, cancellationToken);

    public Task<InventoryAdjustmentDto> AdjustAsync(InventoryAdjustmentRequest request, Guid actorUserId, CancellationToken cancellationToken = default) =>
        repository.AdjustInventoryAsync(request, actorUserId, cancellationToken);
}
