using OJunnySyS.Domain.Inventory;

namespace OJunnySyS.Application.Abstractions;

public sealed record ManufacturingOption(Guid Id, string Label);
public sealed record ManufacturingBoard(IReadOnlyList<ManufacturingOption> Products,
    IReadOnlyList<ManufacturingOption> Warehouses, IReadOnlyList<ManufacturingOrder> Orders);
public interface IManufacturingService
{
    Task<ManufacturingReconciliation> ReconcileAsync(Guid orderId);
    Task<ManufacturingBoard> GetManufacturingAsync();
    Task DraftAsync(Guid key, Guid warehouse, Guid output, decimal quantity, IReadOnlyList<MaterialRequirement> materials);
    Task<bool> ManufactureAsync(Guid orderId);
}
