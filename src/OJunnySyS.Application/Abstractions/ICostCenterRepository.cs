using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Abstractions;

public interface ICostCenterRepository
{
    Task<IReadOnlyList<CostCenter>> GetAsync(bool includeInactive, CancellationToken ct = default);
    Task<CostCenter> CreateAsync(CreateCostCenterRequest request, CancellationToken ct = default);
    Task<CostCenter> UpdateAsync(Guid id, UpdateCostCenterRequest request, CancellationToken ct = default);
    Task<CostCenter> SetActiveAsync(Guid id, SetCostCenterActiveRequest request, CancellationToken ct = default);
}
