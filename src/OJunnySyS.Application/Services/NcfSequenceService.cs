using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

public sealed class NcfSequenceService(INcfSequenceRepository repository)
{
    public async Task<IReadOnlyList<NcfSequenceDto>> GetAsync(CancellationToken cancellationToken = default) =>
        (await repository.GetAsync(cancellationToken)).Select(x => x.ToDto()).ToArray();

    public async Task<NcfSequenceDto> CreateAsync(CreateNcfSequenceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (await repository.CreateAsync(request with { Type = request.Type?.Trim().ToUpperInvariant() ?? string.Empty }, cancellationToken)).ToDto();
    }

    public async Task<NcfSequenceDto> DeactivateAsync(Guid id, CancellationToken cancellationToken = default) =>
        (await repository.DeactivateAsync(id, cancellationToken)).ToDto();
}
