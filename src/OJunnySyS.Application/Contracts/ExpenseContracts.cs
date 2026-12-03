using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Contracts;

public sealed record CreateExpenseRequest(Guid IdempotencyKey, DateOnly IssuedOn, string Description,
    Guid? SupplierId, string? SupplierDocumentNumber, Guid? TaxProfileId, decimal Subtotal,
    Guid ExpenseAccountId, Guid PaymentMethodId, string? RegisterCode, Guid? CostCenterId, Guid? RecurringOccurrenceId = null,
    Guid? ApprovalRequestId = null);

public sealed record ExpenseDto(Guid Id, string Number, DateOnly IssuedOn, string Description,
    Guid? SupplierId, string? SupplierName, string? SupplierDocumentNumber, Guid? TaxProfileId,
    decimal TaxRate, decimal Subtotal, decimal TaxAmount, decimal Total,
    Guid ExpenseAccountId, string ExpenseAccountCode, string ExpenseAccountName,
    Guid PaymentMethodId, string PaymentMethodName, PaymentMethodType PaymentMethodType,
    string PaymentAccountName, string? RegisterCode, string? CashNumber, Guid? CostCenterId, string? CostCenterName,
    DateTimeOffset CreatedAtUtc, Guid? ApprovalRequestId = null);

public static class ExpenseMappings
{
    public static ExpenseDto ToDto(this Expense expense) => new(
        expense.Id, expense.Number, expense.IssuedOn, expense.Description, expense.SupplierId,
        expense.SupplierName, expense.SupplierDocumentNumber, expense.TaxProfileId,
        expense.TaxRate, expense.Subtotal, expense.TaxAmount, expense.Total,
        expense.ExpenseAccountId, expense.ExpenseAccountCode, expense.ExpenseAccountName,
        expense.PaymentMethodId, expense.PaymentMethodName, expense.PaymentMethodType,
        expense.PaymentAccountName, expense.RegisterCode, expense.CashNumber, expense.CostCenterId, expense.CostCenterName,
        expense.CreatedAtUtc, expense.ApprovalRequestId);
}
