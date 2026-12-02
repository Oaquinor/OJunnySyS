using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Contracts;

public sealed record CreateRecurringExpenseRequest(string Name, string Description, Guid? SupplierId,
    Guid? TaxProfileId, decimal Subtotal, Guid ExpenseAccountId, Guid PaymentMethodId,
    Guid? CostCenterId, ExpenseRecurrence Recurrence, DateOnly StartsOn, DateOnly? EndsOn);
public sealed record RecurringExpenseScheduleDto(Guid Id, string Name, string Description, Guid? SupplierId,
    Guid? TaxProfileId, decimal Subtotal, Guid ExpenseAccountId, Guid PaymentMethodId, Guid? CostCenterId,
    ExpenseRecurrence Recurrence, DateOnly StartsOn, DateOnly? EndsOn, DateOnly NextDueOn, bool IsActive, long Revision);
public sealed record RecurringExpenseOccurrenceDto(Guid Id, Guid ScheduleId, string ScheduleName,
    string Description, decimal Subtotal, Guid? SupplierId, Guid? TaxProfileId, Guid ExpenseAccountId,
    Guid PaymentMethodId, Guid? CostCenterId, ExpenseRecurrence Recurrence, DateOnly DueOn,
    bool IsPending, string? Resolution, Guid? ExpenseId);
public static class RecurringExpenseMappings
{
    public static RecurringExpenseScheduleDto ToDto(this RecurringExpenseSchedule x) => new(x.Id, x.Name, x.Description, x.SupplierId, x.TaxProfileId, x.Subtotal, x.ExpenseAccountId, x.PaymentMethodId, x.CostCenterId, x.Recurrence, x.StartsOn, x.EndsOn, x.NextDueOn, x.IsActive, x.Revision);
}
