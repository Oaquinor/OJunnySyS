using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Services;

public sealed class ElectronicFiscalSequenceService(IElectronicFiscalSequenceRepository repository)
{
    public async Task<IReadOnlyList<ElectronicFiscalSequenceDto>> GetAsync(CancellationToken cancellationToken = default) =>
        (await repository.GetAsync(cancellationToken)).Select(ToDto).ToArray();

    public async Task<ElectronicFiscalSequenceDto> CreateAsync(CreateElectronicFiscalSequenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var created = await repository.CreateAsync(request with { DocumentType = request.DocumentType?.Trim() ?? string.Empty }, cancellationToken);
        return ToDto(created);
    }

    public async Task<ElectronicFiscalSequenceDto> DeactivateAsync(Guid id, long expectedRevision,
        CancellationToken cancellationToken = default) =>
        ToDto(await repository.DeactivateAsync(id, expectedRevision, cancellationToken));

    private static ElectronicFiscalSequenceDto ToDto(ElectronicFiscalSequence sequence) =>
        new(sequence.Id, sequence.DocumentType, sequence.FirstNumber, sequence.LastNumber, sequence.NextNumber,
            sequence.ValidThrough, sequence.IsActive, sequence.IsExhausted, sequence.Remaining, sequence.Revision);
}
