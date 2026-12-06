using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Contracts;

public sealed record AccountingPeriodDto(Guid? Id, DateOnly PeriodStart, bool IsClosed, Guid? ClosedByUserId,
    DateTimeOffset? ClosedAtUtc, string? CloseReason, Guid? ReopenedByUserId, DateTimeOffset? ReopenedAtUtc,
    string? ReopenReason, long Revision);
public sealed record AccountingPeriodYearDto(int Year, IReadOnlyList<AccountingPeriodDto> Periods);
public sealed record CloseAccountingPeriodRequest(string Reason, long? ExpectedRevision = null);
public sealed record ReopenAccountingPeriodRequest(string Reason, long ExpectedRevision);

public static class AccountingPeriodMappings
{
    public static AccountingPeriodDto ToDto(this AccountingPeriodControl period) => new(period.Id, period.PeriodStart,
        period.IsClosed, period.ClosedByUserId, period.ClosedAtUtc, period.CloseReason,
        period.ReopenedByUserId, period.ReopenedAtUtc, period.ReopenReason, period.Revision);
}
