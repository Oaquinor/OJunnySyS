using OJunnySyS.Domain.HumanResources;

namespace OJunnySyS.Application.Abstractions;

public sealed record PayrollBoard(IReadOnlyList<PayrollEmployee> Employees, IReadOnlyList<PayrollAccrual> Periods, bool CanPost);

public sealed record PayrollAdjustmentInput(PayrollAdjustmentType Type, string Description, decimal Amount);

public interface IPayrollRepository
{
    Task<PayrollBoard> LoadAsync();
    Task AddEmployeeAsync(string code, string name, decimal rate);
    Task CalculateAsync(Guid employee, DateOnly from, DateOnly to, int days, decimal bonus, decimal deduction, IReadOnlyCollection<PayrollAdjustmentInput>? adjustments = null);
    Task ReviewAsync(Guid id);
    Task PostAsync(Guid id);
}
