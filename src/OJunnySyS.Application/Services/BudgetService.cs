using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class BudgetService(IBudgetRepository repository)
{
    public Task<BudgetReportDto> GetReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        ValidateRange(from, to);
        return repository.GetReportAsync(from, to, ct);
    }

    public Task<BudgetAllocationDto> SaveAllocationAsync(SaveBudgetAllocationRequest request, CancellationToken ct = default)
    {
        if (request.PeriodStart.Day != 1) throw new DomainException("Selecciona un mes válido para el presupuesto.");
        if (request.ExpectedRevision is < 0) throw new DomainException("La revisión del presupuesto no es válida.");
        return repository.SaveAllocationAsync(request, ct);
    }

    public Task DeleteAllocationAsync(Guid id, DeleteBudgetAllocationRequest request, CancellationToken ct = default)
    {
        if (id == Guid.Empty || request.ExpectedRevision < 0) throw new DomainException("La asignación del presupuesto no es válida.");
        return repository.DeleteAllocationAsync(id, request, ct);
    }

    private static void ValidateRange(DateOnly from, DateOnly to)
    {
        if (from.Day != 1 || to.Day != 1 || from > to || (to.Year - from.Year) * 12 + to.Month - from.Month > 11)
            throw new DomainException("Selecciona un rango de hasta 12 meses, comenzando el primer día de cada mes.");
    }
}
