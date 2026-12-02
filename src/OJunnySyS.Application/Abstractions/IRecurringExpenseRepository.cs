using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Abstractions;

public interface IRecurringExpenseRepository
{
    Task<IReadOnlyList<RecurringExpenseSchedule>> GetSchedulesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RecurringExpenseOccurrenceDto>> GetOccurrencesAsync(CancellationToken ct = default);
    Task<RecurringExpenseSchedule> CreateAsync(CreateRecurringExpenseRequest request, CancellationToken ct = default);
    Task<RecurringExpenseSchedule> UpdateAsync(Guid scheduleId, CreateRecurringExpenseRequest request, long expectedRevision, CancellationToken ct = default);
    Task<IReadOnlyList<RecurringExpenseOccurrenceDto>> PrepareDueAsync(DateOnly today, CancellationToken ct = default);
    Task SkipAsync(Guid occurrenceId, CancellationToken ct = default);
    Task SetActiveAsync(Guid scheduleId, bool active, long expectedRevision, CancellationToken ct = default);
}
