using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IBudgetRepository
{
    Task<BudgetReportDto> GetReportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<BudgetAllocationDto> SaveAllocationAsync(SaveBudgetAllocationRequest request, CancellationToken cancellationToken = default);
    Task DeleteAllocationAsync(Guid allocationId, DeleteBudgetAllocationRequest request, CancellationToken cancellationToken = default);
}
