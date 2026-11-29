using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Services;

internal static class SaleDtoMapper
{
    public static SaleDto ToDto(Sale sale) => new(sale.Id, sale.Number, sale.CustomerName, sale.Subtotal, sale.TaxAmount, sale.Total,
        sale.PaymentMethod, sale.CreatedAtUtc, sale.Status,
        sale.Payments.Count == 0 ? (sale.PaymentMethod == PaymentMethod.Credit ? "Crédito" : null)
            : string.Join(" + ", sale.Payments.Select(payment => payment.MethodName).Distinct()),
        sale.SellerName, sale.DueDate, sale.AmountPaid, sale.BalanceDue);
}
