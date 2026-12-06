namespace OJunnySyS.Application.Contracts;

public sealed record BudgetAllocationDto(Guid Id, DateOnly PeriodStart, Guid AccountId, string AccountCode, string AccountName,
    Guid? CostCenterId, string? CostCenterCode, string CostCenterName, decimal PlannedAmount, decimal CommittedAmount,
    decimal ExecutedAmount, decimal AvailableAmount, decimal ExecutionPercent, long Revision);
public sealed record BudgetReportDto(DateOnly From, DateOnly To, IReadOnlyList<BudgetAllocationDto> Allocations,
    decimal PlannedAmount, decimal CommittedAmount, decimal ExecutedAmount, decimal AvailableAmount);
public sealed record SaveBudgetAllocationRequest(DateOnly PeriodStart, Guid AccountId, Guid? CostCenterId, decimal PlannedAmount,
    long? ExpectedRevision = null);
public sealed record DeleteBudgetAllocationRequest(long ExpectedRevision);
