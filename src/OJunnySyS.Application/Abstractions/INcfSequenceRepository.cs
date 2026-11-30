using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Abstractions;

public interface INcfSequenceRepository
{
    Task<IReadOnlyList<NcfSequence>> GetAsync(CancellationToken cancellationToken = default);
    Task<NcfSequence> CreateAsync(CreateNcfSequenceRequest request, CancellationToken cancellationToken = default);
    Task<NcfSequence> DeactivateAsync(Guid id, CancellationToken cancellationToken = default);
}
