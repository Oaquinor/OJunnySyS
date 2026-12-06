using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Abstractions;

public interface IAccountingPeriodRepository
{
    Task<IReadOnlyList<AccountingPeriodControl>> GetYearAsync(int year, CancellationToken cancellationToken = default);
    Task<AccountingPeriodControl> CloseAsync(DateOnly periodStart, Guid actorId, string reason,
        long? expectedRevision, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<AccountingPeriodControl> ReopenAsync(DateOnly periodStart, Guid actorId, string reason,
        long expectedRevision, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
}
