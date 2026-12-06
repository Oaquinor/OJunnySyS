using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class AccountingPeriodService(IAccountingPeriodRepository repository, ITenantContext tenantContext, IBusinessClock clock)
{
    public async Task<AccountingPeriodYearDto> GetYearAsync(int year, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        if (year is < 2000 or > 9998 || year > today.Year + 1) throw new DomainException("El año contable solicitado no es válido.");
        var controls = await repository.GetYearAsync(year, ct);
        var byMonth = controls.ToDictionary(x => x.PeriodStart.Month);
        var periods = Enumerable.Range(1, 12).Select(month => byMonth.TryGetValue(month, out var control)
            ? control.ToDto()
            : new AccountingPeriodDto(null, new DateOnly(year, month, 1), false, null, null, null, null, null, null, 0)).ToArray();
        return new(year, periods);
    }

    public Task<AccountingPeriodDto> CloseAsync(DateOnly periodStart, CloseAccountingPeriodRequest request, CancellationToken ct = default)
    {
        EnsureEndedMonth(periodStart);
        var actorId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para cerrar un período contable.");
        return CloseCoreAsync(periodStart, actorId, request, ct);
    }

    public Task<AccountingPeriodDto> ReopenAsync(DateOnly periodStart, ReopenAccountingPeriodRequest request, CancellationToken ct = default)
    {
        EnsureMonth(periodStart);
        var actorId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para reabrir un período contable.");
        return ReopenCoreAsync(periodStart, actorId, request, ct);
    }

    private async Task<AccountingPeriodDto> CloseCoreAsync(DateOnly periodStart, Guid actorId, CloseAccountingPeriodRequest request, CancellationToken ct) =>
        (await repository.CloseAsync(periodStart, actorId, request.Reason, request.ExpectedRevision,
            clock.UtcNow, ct)).ToDto();

    private async Task<AccountingPeriodDto> ReopenCoreAsync(DateOnly periodStart, Guid actorId, ReopenAccountingPeriodRequest request, CancellationToken ct) =>
        (await repository.ReopenAsync(periodStart, actorId, request.Reason, request.ExpectedRevision,
            clock.UtcNow, ct)).ToDto();

    private void EnsureEndedMonth(DateOnly periodStart)
    {
        EnsureMonth(periodStart);
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        if (periodStart.AddMonths(1).AddDays(-1) > today)
            throw new DomainException("Solo se puede cerrar un período después de finalizar el mes.");
    }

    private static void EnsureMonth(DateOnly periodStart)
    {
        if (periodStart == default || periodStart.Day != 1) throw new DomainException("Selecciona el primer día de un mes contable válido.");
    }
}
