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

    public Task<InventoryKardexPageData> GetKardexPageAsync(Guid productId, Guid warehouseId, DateOnly from, DateOnly to, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (productId == Guid.Empty || warehouseId == Guid.Empty) throw new OJunnySyS.Domain.Common.DomainException("Selecciona un producto y un almacén.");
        if (from > to) throw new OJunnySyS.Domain.Common.DomainException("La fecha inicial debe ser anterior o igual a la fecha final.");
        return repository.GetKardexPageAsync(productId, warehouseId, from, to, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), cancellationToken);
    }
}
