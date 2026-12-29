using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public static class SalesInvoiceManualPriceRules
{
    public static void ValidateTotal(decimal total)
    {
        if (total > 999999999999.99m)
            throw new DomainException("El importe de la factura supera el límite permitido.");
    }
    public static IReadOnlyDictionary<Guid, SalesInvoiceManualPrice> Validate(PrepareSalesInvoiceRequest invoice)
    {
        var prices = invoice.ManualPrices ?? [];
        if (prices.Count > 200 || prices.Any(x => x is null || x.ProductId == Guid.Empty ||
                x.UnitPrice is < 0m or > 9999999999.99m || x.UnitPrice != decimal.Round(x.UnitPrice, 2) || string.IsNullOrWhiteSpace(x.Reason) || x.Reason.Trim().Length > 300 || x.CurrencyCode is null || x.CurrencyCode.Length != 3 || x.CurrencyCode.Any(c => !char.IsAsciiLetterUpper(c))))
            throw new DomainException("Los precios manuales deben ser positivos o cero, tener hasta dos decimales, motivo y moneda válida.");
        if (prices.Select(x => x.ProductId).Distinct().Count() != prices.Count ||
            prices.Any(x => !invoice.Lines.Any(line => line.ProductId == x.ProductId)))
            throw new DomainException("Cada precio manual debe corresponder a un artículo de la factura y aparecer una sola vez.");
        return prices.ToDictionary(x => x.ProductId, x => x with { Reason = x.Reason.Trim() });
    }
}
