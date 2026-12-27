using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IFixedAssetRepository
{
    Task<IReadOnlyList<FixedAssetDto>> SearchAsync(string? search, CancellationToken cancellationToken = default);
    Task<FixedAssetSummaryDto> GetSummaryAsync(string? search, CancellationToken cancellationToken = default);
    Task<FixedAssetDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<FixedAssetDto> CreateAsync(CreateFixedAssetRequest request, CancellationToken cancellationToken = default);
    Task<FixedAssetDto?> UpdateAsync(Guid id, UpdateFixedAssetRequest request, CancellationToken cancellationToken = default);
    Task<FixedAssetDto?> SetActiveAsync(Guid id, SetFixedAssetActiveRequest request, CancellationToken cancellationToken = default);
}
