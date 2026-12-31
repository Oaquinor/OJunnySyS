using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Web.Presentation;

// A print projection only. A certificate does not issue a credit, a return or a stock movement.
public sealed record AfterSaleItem(Guid Id, int Position, string Product, string? Sku, decimal Remaining);
public sealed record AfterSaleDocument(Guid SaleId, string Number, DateOnly SoldOn, string Issuer,
    string? TaxIdentifier, string? Phone, string? Address, string? Customer, IReadOnlyList<AfterSaleItem> Items)
{
    public static AfterSaleItem[] Eligible(SaleReceiptDto receipt, bool showSku = true)
    {
        if (receipt.Status != SaleStatus.Completed) return [];
        var returned = (receipt.Returns ?? []).SelectMany(r => r.Lines)
            .GroupBy(l => l.SaleLineId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        return receipt.Lines.Select((line, i) => new AfterSaleItem(line.SaleLineId, i + 1, line.ProductName,
            showSku ? line.Sku : null, line.Quantity - returned.GetValueOrDefault(line.SaleLineId)))
            .Where(item => item.Remaining > 0).ToArray();
    }

    public static AfterSaleDocument From(SaleReceiptDto receipt, TenantBusinessSettingsDto company, DateOnly soldOn, bool gift = false)
    {
        var branch = receipt.BranchPrintDetails;
        var visibility = ReceiptVisibility.For(receipt, company);
        var issuer = new[] { branch?.LegalName, company.LegalName, company.Name }
            .First(s => !string.IsNullOrWhiteSpace(s))!;
        return new(receipt.Id, receipt.Number, soldOn, issuer, branch?.TaxIdentifier ?? company.TaxIdentifier,
            branch?.BusinessPhone ?? company.BusinessPhone, branch?.BusinessAddress ?? company.BusinessAddress,
            !gift && visibility.Customer ? receipt.CustomerName : null,
            Eligible(receipt, visibility.Sku));
    }

    public bool Matches(AfterSaleDocument current) =>
        (this with { Items = current.Items }) == current && Items.SequenceEqual(current.Items);

    public string? ValidateGift(IReadOnlyDictionary<Guid, decimal> quantities)
    {
        if (quantities.Count != Items.Count || Items.Any(i => !quantities.TryGetValue(i.Id, out var q)
            || q < 0 || q > i.Remaining || decimal.Round(q, 4) != q))
            return "Comprueba las cantidades y los artículos disponibles.";
        return quantities.Values.Any(q => q > 0) ? null : "Elige al menos un artículo para el regalo.";
    }

    public string? ValidateWarranty(Guid? id, decimal? units, DateOnly? until, string serial, string terms)
    {
        if (Items.FirstOrDefault(i => i.Id == id) is not { } item) return "Selecciona el artículo de la venta.";
        if (units is null or <= 0 || units > item.Remaining || decimal.Round(units.Value, 4) != units)
            return "Revisa la cantidad disponible. Usa hasta cuatro decimales.";
        if (!string.IsNullOrWhiteSpace(serial) && units != 1) return "Usa una unidad por número de serie.";
        if (serial.Length > 80) return "La serie admite hasta 80 caracteres.";
        if (until is null || until < SoldOn) return "Indica una fecha de vencimiento igual o posterior a la compra.";
        if (string.IsNullOrWhiteSpace(terms) || terms.Length > 800 || terms.Count(c => c == '\n') > 12)
            return "Detalla la cobertura en un máximo de 800 caracteres y 13 líneas.";
        return null;
    }
}
