using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Abstractions;

public interface IElectronicFiscalSequenceRepository
{
    Task<IReadOnlyList<ElectronicFiscalSequence>> GetAsync(CancellationToken cancellationToken = default);
    Task<ElectronicFiscalSequence> CreateAsync(CreateElectronicFiscalSequenceRequest request, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalSequence> DeactivateAsync(Guid id, long expectedRevision, CancellationToken cancellationToken = default);
}
