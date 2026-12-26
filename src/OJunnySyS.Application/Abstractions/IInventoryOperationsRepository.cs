using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IInventoryOperationsRepository
{
    Task<InventoryTransferResult> TransferInventoryAsync(InventoryTransferRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryAdjustmentDto>> GetInventoryAdjustmentsAsync(int count = 100, CancellationToken cancellationToken = default);
    Task<InventoryAdjustmentDto> AdjustInventoryAsync(InventoryAdjustmentRequest request, Guid actorUserId, CancellationToken cancellationToken = default);
    Task<InventoryKardexPageData> GetKardexPageAsync(Guid productId, Guid warehouseId, DateOnly from, DateOnly to, int page, int pageSize, CancellationToken cancellationToken = default);
}
