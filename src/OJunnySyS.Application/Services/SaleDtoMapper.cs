using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Services;

internal static class SaleDtoMapper
{
    public static SaleDto ToDto(Sale sale) => new(sale.Id, sale.Number, sale.CustomerName, sale.Subtotal, sale.TaxAmount, sale.Total,
        sale.PaymentMethod, sale.CreatedAtUtc, sale.Status,
        sale.Payments.Count == 0 ? (sale.PaymentMethod == PaymentMethod.Credit ? "Crédito" : null)
            : string.Join(" + ", sale.Payments.Select(payment => payment.MethodName).Distinct()),
        sale.SellerName, sale.DueDate, sale.AmountPaid, sale.BalanceDue,
        sale.Payments.Select(x => new SalePaymentHistoryDto(x.MethodName, x.Amount, x.CreatedAtUtc)).ToArray(),
        sale.Receipts.Select(x => new CustomerReceiptHistoryDto(x.Number, x.MethodName, x.Amount, x.Reference, x.CreatedAtUtc)).ToArray(),
        sale.Returns.Select(x => new SaleReturnHistoryDto(x.Number, x.Total, x.ReceivableCredit, x.RefundAmount, x.CreatedAtUtc)).ToArray(),
        sale.FiscalNcfType, sale.FiscalNcf, sale.Origin);
}
