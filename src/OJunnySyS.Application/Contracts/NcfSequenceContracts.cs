namespace OJunnySyS.Application.Contracts;

public sealed record NcfSequenceDto(Guid Id, string Type, long FirstNumber, long LastNumber, long NextNumber,
    DateOnly ValidThrough, bool IsActive, bool IsExhausted, long Remaining, DateTimeOffset CreatedAtUtc);
public sealed record CreateNcfSequenceRequest(string Type, long FirstNumber, long LastNumber, DateOnly ValidThrough);

public static class NcfSequenceMappings
{
    public static NcfSequenceDto ToDto(this OJunnySyS.Domain.Fiscal.NcfSequence sequence) => new(
        sequence.Id, sequence.Type, sequence.FirstNumber, sequence.LastNumber, sequence.NextNumber,
        sequence.ValidThrough, sequence.IsActive, sequence.IsExhausted, sequence.Remaining, sequence.CreatedAtUtc);
}
