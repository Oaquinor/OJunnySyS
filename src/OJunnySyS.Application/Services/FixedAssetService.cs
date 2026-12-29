using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Services;

public sealed class FixedAssetService(IFixedAssetRepository repository)
{
    public Task<IReadOnlyList<FixedAssetDto>> SearchAsync(string? search, CancellationToken ct = default)
    {
        if (search?.Trim().Length > 100) throw new DomainException("El filtro de búsqueda no puede superar 100 caracteres.");
        return repository.SearchAsync(search?.Trim(), ct);
    }

    public Task<FixedAssetSummaryDto> GetSummaryAsync(string? search, CancellationToken ct = default)
    {
        if (search?.Trim().Length > 100) throw new DomainException("El filtro de búsqueda no puede superar 100 caracteres.");
        return repository.GetSummaryAsync(search?.Trim(), ct);
    }

    public Task<FixedAssetDto?> GetAsync(Guid id, CancellationToken ct = default)
    {
        if (id == Guid.Empty) throw new DomainException("El activo seleccionado no es válido.");
        return repository.GetAsync(id, ct);
    }

    public Task<FixedAssetDto> CreateAsync(CreateFixedAssetRequest request, CancellationToken ct = default)
    {
        return repository.CreateAsync(request, ct);
    }

    public Task<FixedAssetDto?> UpdateAsync(Guid id, UpdateFixedAssetRequest request, CancellationToken ct = default)
    {
        if (id == Guid.Empty || request.ExpectedRevision < 0) throw new DomainException("La revisión del activo no es válida.");
        return repository.UpdateAsync(id, request, ct);
    }

    public Task<FixedAssetDto?> SetActiveAsync(Guid id, SetFixedAssetActiveRequest request, CancellationToken ct = default)
    {
        if (id == Guid.Empty || request.ExpectedRevision < 0) throw new DomainException("La revisión del activo no es válida.");
        return repository.SetActiveAsync(id, request, ct);
    }

    public Task<FixedAssetApprovalDto?> GetApprovalAsync(Guid id, CancellationToken ct = default) => repository.GetApprovalAsync(id, ct);
    public Task<FixedAssetApprovalDto> ApproveAsync(Guid id, ApproveFixedAssetRequest request, CancellationToken ct = default) => repository.ApproveAsync(id, request, ct);

    public async Task<FixedAssetDepreciationPreviewDto?> PreviewAsync(Guid id, CancellationToken ct = default)
    {
        var asset = await GetAsync(id, ct);
        if (asset is null) return null;

        var periods = FixedAssetDepreciationCalculator.Preview(asset.AcquiredOn, asset.AcquisitionCost,
            asset.ResidualValue, asset.UsefulLifeMonths)
            .Select(x => new FixedAssetDepreciationPeriodDto(x.PeriodStart, x.Sequence, x.DepreciationAmount, x.ClosingBookValue))
            .ToArray();

        return new FixedAssetDepreciationPreviewDto(asset.Id, asset.Code, asset.Name, asset.AcquisitionCost,
            asset.ResidualValue, asset.UsefulLifeMonths, periods,
            "Estimación lineal de gestión: inicia en el mes de adquisición y ajusta el último período al residual. No es una política fiscal aprobada ni registra asientos contables.");
    }

}
