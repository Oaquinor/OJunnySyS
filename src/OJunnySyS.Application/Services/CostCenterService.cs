using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Services;

public sealed class CostCenterService(ICostCenterRepository repository)
{
    public async Task<IReadOnlyList<CostCenterDto>> GetAsync(bool includeInactive = false, CancellationToken ct = default) =>
        (await repository.GetAsync(includeInactive, ct)).Select(Map).ToArray();

    public async Task<CostCenterDto> CreateAsync(CreateCostCenterRequest request, CancellationToken ct = default) => Map(await repository.CreateAsync(request, ct));
    public async Task<CostCenterDto> UpdateAsync(Guid id, UpdateCostCenterRequest request, CancellationToken ct = default) => Map(await repository.UpdateAsync(id, request, ct));
    public async Task<CostCenterDto> SetActiveAsync(Guid id, SetCostCenterActiveRequest request, CancellationToken ct = default) => Map(await repository.SetActiveAsync(id, request, ct));

    private static CostCenterDto Map(CostCenter center) => new(center.Id, center.Code, center.Name, center.Description, center.IsActive, center.Revision);
}
