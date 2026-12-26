using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Services;

public sealed record DiningPaymentPlan(decimal CashAmount, decimal CashReceived, PaymentMethod CheckoutMethod);

public static class DiningPaymentPlanRules
{
    public static DiningPaymentPlan Create(decimal due, decimal cashReceived, PaymentMethodType? secondType, decimal secondAmount)
    {
        if (due <= 0 || decimal.Round(due, 2) != due || cashReceived < 0 || decimal.Round(cashReceived, 2) != cashReceived)
            throw new DomainException("El total y el efectivo recibido deben ser importes válidos de hasta dos decimales.");

        if (secondType is null)
        {
            if (secondAmount != 0 || cashReceived < due)
                throw new DomainException("Confirma el efectivo recibido para cubrir el total de la cuenta.");
            return new(due, cashReceived, PaymentMethod.Cash);
        }

        if (secondType == PaymentMethodType.Cash || secondAmount <= 0 || secondAmount > due || decimal.Round(secondAmount, 2) != secondAmount)
            throw new DomainException("El segundo medio debe ser distinto de efectivo y cubrir un importe válido de la cuenta.");

        var cashAmount = due - secondAmount;
        if ((cashAmount > 0 && cashReceived < cashAmount) || (cashAmount == 0 && cashReceived != 0))
            throw new DomainException(cashAmount == 0
                ? "No se requiere efectivo cuando el otro medio cubre el total."
                : "El efectivo recibido no cubre el saldo pendiente.");

        var method = cashAmount > 0 ? PaymentMethod.Other : secondType.Value switch
        {
            PaymentMethodType.Card => PaymentMethod.Card,
            PaymentMethodType.Transfer => PaymentMethod.Transfer,
            _ => PaymentMethod.Other
        };
        return new(cashAmount, cashReceived, method);
    }
}
