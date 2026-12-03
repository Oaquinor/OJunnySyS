using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Fiscal;

/// <summary>Builds an e-CF34 credit note from immutable return and original e-CF snapshots.</summary>
public sealed class DgiiElectronicCreditNoteXmlBuilder(DgiiElectronicFiscalXmlValidator validator) : IDgiiElectronicCreditNoteXmlBuilder
{
    public string Build(DgiiElectronicCreditNoteDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        Validate(draft);
        var bases = draft.Lines.GroupBy(x => x.TaxIndicator!.Value).ToDictionary(x => x.Key, x => x.Sum(line => line.NetAmount));
        var taxes = draft.Lines.GroupBy(x => x.TaxIndicator!.Value).ToDictionary(x => x.Key, x => x.Sum(line => line.TaxAmount));
        var taxable = Sum(bases, DgiiTaxIndicator.Itbis18Percent, DgiiTaxIndicator.Itbis16Percent, DgiiTaxIndicator.ItbisZeroRated);
        var exempt = Get(bases, DgiiTaxIndicator.Exempt);
        var nonBillable = Get(bases, DgiiTaxIndicator.NotBillable);
        var totalTax = taxes.Values.Sum();
        var total = draft.Lines.Sum(x => x.NetAmount + x.TaxAmount);
        var creditIndicator = (draft.IssuedAt.Date - draft.ModifiedIssuedAt.Date).TotalDays > 30 ? 1 : 0;

        var idDoc = new XElement("IdDoc", new XElement("TipoeCF", 34), new XElement("eNCF", draft.ENcf),
            new XElement("IndicadorNotaCredito", creditIndicator), new XElement("IndicadorMontoGravado", 0),
            new XElement("TipoIngresos", draft.IncomeType), new XElement("TipoPago", draft.PaymentType));
        var issuer = new XElement("Emisor", new XElement("RNCEmisor", NormalizeRnc(draft.IssuerRnc)),
            new XElement("RazonSocialEmisor", draft.IssuerLegalName.Trim()), new XElement("DireccionEmisor", draft.IssuerAddress.Trim()),
            new XElement("Municipio", ValidateFiscalLocation(draft.IssuerProvince, draft.IssuerMunicipality)),
            new XElement("Provincia", draft.IssuerProvince),
            Optional("TablaTelefonoEmisor", draft.IssuerPhone is null ? null : new XElement("TelefonoEmisor", NormalizePhone(draft.IssuerPhone))),
            Optional("CorreoEmisor", draft.IssuerEmail), new XElement("FechaEmision", Date(draft.IssuedAt)));
        var buyer = new XElement("Comprador", Optional("RNCComprador", draft.BuyerRnc is null ? null : NormalizeRnc(draft.BuyerRnc)),
            Optional("RazonSocialComprador", draft.BuyerName), Optional("CorreoComprador", draft.BuyerEmail),
            Optional("DireccionComprador", draft.BuyerAddress));
        var totals = new XElement("Totales",
            Optional("MontoGravadoTotal", taxable > 0 ? Money(taxable) : null),
            Optional("MontoGravadoI1", Positive(Get(bases, DgiiTaxIndicator.Itbis18Percent))),
            Optional("MontoGravadoI2", Positive(Get(bases, DgiiTaxIndicator.Itbis16Percent))),
            Optional("MontoGravadoI3", Positive(Get(bases, DgiiTaxIndicator.ItbisZeroRated))),
            Optional("MontoExento", Positive(exempt)),
            Optional("ITBIS1", Get(taxes, DgiiTaxIndicator.Itbis18Percent) > 0 ? "18" : null),
            Optional("ITBIS2", Get(taxes, DgiiTaxIndicator.Itbis16Percent) > 0 ? "16" : null),
            Optional("ITBIS3", Get(taxes, DgiiTaxIndicator.ItbisZeroRated) > 0 ? "0" : null),
            Optional("TotalITBIS", Positive(totalTax)),
            Optional("TotalITBIS1", Positive(Get(taxes, DgiiTaxIndicator.Itbis18Percent))),
            Optional("TotalITBIS2", Positive(Get(taxes, DgiiTaxIndicator.Itbis16Percent))),
            Optional("TotalITBIS3", Positive(Get(taxes, DgiiTaxIndicator.ItbisZeroRated))),
            new XElement("MontoTotal", Money(total)), Optional("MontoNoFacturable", Positive(nonBillable)));
        var detail = new XElement("DetallesItems", draft.Lines.Select((line, index) =>
            new XElement("Item", new XElement("NumeroLinea", index + 1),
                new XElement("IndicadorFacturacion", (int)line.TaxIndicator!.Value),
                new XElement("NombreItem", line.Name.Trim()), new XElement("IndicadorBienoServicio", 1),
                new XElement("CantidadItem", line.Quantity.ToString(CultureInfo.InvariantCulture)),
                new XElement("PrecioUnitarioItem", line.UnitPrice.ToString("0.00##", CultureInfo.InvariantCulture)),
                Optional("DescuentoMonto", Positive(line.DiscountAmount)), new XElement("MontoItem", Money(line.NetAmount)))));
        var reference = new XElement("InformacionReferencia", new XElement("NCFModificado", draft.ModifiedENcf),
            new XElement("FechaNCFModificado", Date(draft.ModifiedIssuedAt)), new XElement("CodigoModificacion", draft.ModificationCode),
            Optional("RazonModificacion", draft.Reason));
        var document = new XDocument(new XElement("ECF", new XElement("Encabezado", new XElement("Version", "1.0"),
            idDoc, issuer, buyer, totals), detail, reference,
            new XElement("FechaHoraFirma", draft.SignatureAt.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture))));
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false, OmitXmlDeclaration = true }))
            document.Save(writer);
        var xml = Encoding.UTF8.GetString(buffer.ToArray());
        validator.ValidateElectronicFiscalXml("34", xml, allowUnsignedDocument: true);
        return xml;
    }

    private static void Validate(DgiiElectronicCreditNoteDraft draft)
    {
        if (draft.ENcf is null || !System.Text.RegularExpressions.Regex.IsMatch(draft.ENcf, "^E34\\d{10}$"))
            throw new DomainException("El e-NCF de la nota debe corresponder a una secuencia E34 de diez dígitos.");
        if (string.IsNullOrWhiteSpace(draft.ModifiedENcf) || !System.Text.RegularExpressions.Regex.IsMatch(draft.ModifiedENcf, "^(E(?:31|32)\\d{10}|B(?:01|02|03|04|11|12|13|14|15|16|17)\\d{8})$"))
            throw new DomainException("La factura original que modifica la nota electrónica no es válida.");
        if (draft.IssuerLegalName?.Trim().Length is < 2 or > 150 || draft.IssuerAddress?.Trim().Length is < 2 or > 100)
            throw new DomainException("Completa la razón social y dirección fiscal del emisor.");
        _ = ValidateFiscalLocation(draft.IssuerProvince, draft.IssuerMunicipality);
        _ = NormalizeRnc(draft.IssuerRnc);
        if (draft.BuyerRnc is not null) _ = NormalizeRnc(draft.BuyerRnc);
        if (draft.BuyerName?.Length > 150 || draft.BuyerAddress?.Length > 100 || draft.BuyerEmail?.Length > 80)
            throw new DomainException("Los datos del comprador exceden los límites del formato DGII.");
        if (draft.IncomeType is not ("01" or "02" or "03" or "04" or "05" or "06") || draft.PaymentType is not ("1" or "2" or "3"))
            throw new DomainException("El tipo de ingreso o pago no cumple el formato DGII.");
        if (draft.ModificationCode is not (1 or 3) || draft.Reason?.Trim().Length > 90)
            throw new DomainException("La causa de modificación de la nota de crédito no es válida.");
        if (draft.Lines is not { Count: > 0 and <= 200 }) throw new DomainException("La nota debe contener entre 1 y 200 líneas devueltas.");
        foreach (var line in draft.Lines)
        {
            if (string.IsNullOrWhiteSpace(line.Name) || line.Name.Length > 80 || line.Quantity <= 0 || line.UnitPrice < 0 ||
                line.DiscountAmount < 0 || line.NetAmount < 0 || line.TaxAmount < 0 || line.TaxIndicator is null)
                throw new DomainException("Cada línea de la nota requiere descripción, cantidad, importes e indicador fiscal DGII.");
            if (decimal.Round(line.NetAmount * line.TaxRate, 2, MidpointRounding.AwayFromZero) != line.TaxAmount ||
                decimal.Round(line.UnitPrice * line.Quantity - line.DiscountAmount, 2, MidpointRounding.AwayFromZero) != line.NetAmount ||
                !IndicatorMatchesRate(line.TaxIndicator.Value, line.TaxRate))
                throw new DomainException("Los importes de la nota no coinciden con el histórico fiscal de la venta.");
        }
    }

    private static bool IndicatorMatchesRate(DgiiTaxIndicator indicator, decimal rate) => indicator switch
    {
        DgiiTaxIndicator.NotBillable or DgiiTaxIndicator.ItbisZeroRated or DgiiTaxIndicator.Exempt => rate == 0m,
        DgiiTaxIndicator.Itbis18Percent => rate == 0.18m,
        DgiiTaxIndicator.Itbis16Percent => rate == 0.16m,
        _ => false
    };

    private static string NormalizeRnc(string value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        if (!System.Text.RegularExpressions.Regex.IsMatch(digits, "^(\\d{9}|\\d{11})$"))
            throw new DomainException("El RNC o cédula debe tener 9 u 11 dígitos.");
        return digits;
    }
    private static string NormalizePhone(string value)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length != 10) throw new DomainException("El teléfono del emisor debe tener 10 dígitos.");
        return $"{digits[..3]}-{digits[3..6]}-{digits[6..]}";
    }

    private static string ValidateFiscalLocation(string? province, string? municipality)
    {
        if (province is null || municipality is null || !System.Text.RegularExpressions.Regex.IsMatch(province, "^\\d{2}0000$") ||
            !System.Text.RegularExpressions.Regex.IsMatch(municipality, "^\\d{6}$") || !municipality.StartsWith(province[..2], StringComparison.Ordinal) ||
            municipality == province)
            throw new DomainException("Selecciona el municipio y la provincia fiscal desde la lista oficial DGII antes de emitir.");
        return municipality;
    }
    private static string Date(DateTimeOffset value) => value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
    private static string Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);
    private static string? Positive(decimal value) => value > 0 ? Money(value) : null;
    private static decimal Get(IReadOnlyDictionary<DgiiTaxIndicator, decimal> values, DgiiTaxIndicator key) => values.GetValueOrDefault(key);
    private static decimal Sum(IReadOnlyDictionary<DgiiTaxIndicator, decimal> values, params DgiiTaxIndicator[] keys) => keys.Sum(x => Get(values, x));
    private static XElement? Optional(string name, string? value) => string.IsNullOrWhiteSpace(value) ? null : new XElement(name, value.Trim());
    private static XElement? Optional(string name, XElement? element) => element is null ? null : new XElement(name, element);
}
