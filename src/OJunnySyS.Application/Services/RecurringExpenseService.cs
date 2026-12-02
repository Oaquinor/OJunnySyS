using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class RecurringExpenseService(IRecurringExpenseRepository repository, IBusinessClock clock)
{
    public async Task<IReadOnlyList<RecurringExpenseScheduleDto>> GetSchedulesAsync(CancellationToken ct = default) => (await repository.GetSchedulesAsync(ct)).Select(x => x.ToDto()).ToArray();
    public Task<IReadOnlyList<RecurringExpenseOccurrenceDto>> GetOccurrencesAsync(CancellationToken ct = default) => repository.GetOccurrencesAsync(ct);
    public async Task<RecurringExpenseScheduleDto> CreateAsync(CreateRecurringExpenseRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        if (request.StartsOn > today.AddYears(2)) throw new DomainException("La fecha inicial no puede estar a más de dos años.");
        return (await repository.CreateAsync(request with { Name = request.Name?.Trim() ?? "", Description = request.Description?.Trim() ?? "" }, ct)).ToDto();
    }
    public async Task<RecurringExpenseScheduleDto> UpdateAsync(Guid scheduleId, CreateRecurringExpenseRequest request, long expectedRevision, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (scheduleId == Guid.Empty || expectedRevision < 1) throw new DomainException("La programación seleccionada no es válida.");
        return (await repository.UpdateAsync(scheduleId, request with { Name = request.Name?.Trim() ?? "", Description = request.Description?.Trim() ?? "" }, expectedRevision, ct)).ToDto();
    }
    public Task<IReadOnlyList<RecurringExpenseOccurrenceDto>> PrepareDueAsync(CancellationToken ct = default) =>
        repository.PrepareDueAsync(DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime), ct);
    public Task SkipAsync(Guid occurrenceId, CancellationToken ct = default) => repository.SkipAsync(occurrenceId, ct);
    public Task SetActiveAsync(Guid scheduleId, bool active, long expectedRevision, CancellationToken ct = default) => repository.SetActiveAsync(scheduleId, active, expectedRevision, ct);
}
