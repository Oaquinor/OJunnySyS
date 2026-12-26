using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Fiscal;

/// <summary>Creates a DGII XSD-valid ECF32 from an immutable sale snapshot.</summary>
public sealed class DgiiConsumerInvoiceXmlBuilder(DgiiElectronicFiscalXmlValidator validator) : IDgiiConsumerInvoiceXmlBuilder
{
    private static readonly string[] RfceTotals = ["MontoGravadoTotal", "MontoGravadoI1", "MontoGravadoI2", "MontoGravadoI3",
        "MontoExento", "TotalITBIS", "TotalITBIS1", "TotalITBIS2", "TotalITBIS3", "MontoImpuestoAdicional",
        "ImpuestosAdicionales", "MontoTotal", "MontoNoFacturable", "MontoPeriodo"];

    public string Build(DgiiConsumerInvoiceDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        Validate(draft);
        var bases = draft.Lines.GroupBy(x => x.TaxIndicator!.Value)
            .ToDictionary(x => x.Key, x => x.Sum(line => line.NetAmount));
        var taxes = draft.Lines.GroupBy(x => x.TaxIndicator!.Value)
            .ToDictionary(x => x.Key, x => x.Sum(line => line.TaxAmount));
        var taxableBase = Sum(bases, DgiiTaxIndicator.Itbis18Percent, DgiiTaxIndicator.Itbis16Percent, DgiiTaxIndicator.ItbisZeroRated);
        var exemptBase = Get(bases, DgiiTaxIndicator.Exempt);
        var nonBillable = Get(bases, DgiiTaxIndicator.NotBillable);
        var totalTax = taxes.Values.Sum();
        var total = draft.Lines.Sum(x => x.NetAmount + x.TaxAmount);
        var documentType = draft.DocumentType;

        var idDoc = new XElement("IdDoc",
            new XElement("TipoeCF", documentType), new XElement("eNCF", draft.ENcf),
            documentType == "31" ? new XElement("FechaVencimientoSecuencia", Date(draft.SequenceExpiresAt!.Value.ToDateTime(TimeOnly.MinValue))) : null,
            new XElement("IndicadorMontoGravado", 0),
            new XElement("TipoIngresos", draft.IncomeType), new XElement("TipoPago", draft.PaymentType),
            documentType == "31" && draft.PaymentDueDate is { } dueDate ? new XElement("FechaLimitePago", Date(dueDate.ToDateTime(TimeOnly.MinValue))) : null,
            draft.Payments.Count == 0 ? null : new XElement("TablaFormasPago", draft.Payments.Select(x =>
                new XElement("FormaDePago", new XElement("FormaPago", x.Form), new XElement("MontoPago", Money(x.Amount))))));
        var issuer = new XElement("Emisor", new XElement("RNCEmisor", NormalizeRnc(draft.IssuerRnc)),
            new XElement("RazonSocialEmisor", draft.IssuerLegalName.Trim()), new XElement("DireccionEmisor", draft.IssuerAddress.Trim()),
            new XElement("Municipio", ValidateFiscalLocation(draft.IssuerProvince, draft.IssuerMunicipality)),
            new XElement("Provincia", draft.IssuerProvince),
            Optional("TablaTelefonoEmisor", draft.IssuerPhone is null ? null : new XElement("TelefonoEmisor", NormalizePhone(draft.IssuerPhone))),
            Optional("CorreoEmisor", draft.IssuerEmail), new XElement("FechaEmision", Date(draft.IssuedAt)));
        var buyer = new XElement("Comprador", documentType == "31"
                ? new XElement("RNCComprador", NormalizeRnc(draft.BuyerRnc!))
                : Optional("RNCComprador", draft.BuyerRnc is null ? null : NormalizeRnc(draft.BuyerRnc)),
            documentType == "31" ? new XElement("RazonSocialComprador", draft.BuyerName!.Trim()) : Optional("RazonSocialComprador", draft.BuyerName),
            Optional("CorreoComprador", draft.BuyerEmail),
            Optional("DireccionComprador", draft.BuyerAddress));
        var totals = new XElement("Totales",
            Optional("MontoGravadoTotal", taxableBase > 0 ? Money(taxableBase) : null),
            Optional("MontoGravadoI1", Get(bases, DgiiTaxIndicator.Itbis18Percent) > 0 ? Money(Get(bases, DgiiTaxIndicator.Itbis18Percent)) : null),
            Optional("MontoGravadoI2", Get(bases, DgiiTaxIndicator.Itbis16Percent) > 0 ? Money(Get(bases, DgiiTaxIndicator.Itbis16Percent)) : null),
            Optional("MontoGravadoI3", Get(bases, DgiiTaxIndicator.ItbisZeroRated) > 0 ? Money(Get(bases, DgiiTaxIndicator.ItbisZeroRated)) : null),
            Optional("MontoExento", exemptBase > 0 ? Money(exemptBase) : null),
            Optional("ITBIS1", Get(taxes, DgiiTaxIndicator.Itbis18Percent) > 0 ? "18" : null),
            Optional("ITBIS2", Get(taxes, DgiiTaxIndicator.Itbis16Percent) > 0 ? "16" : null),
            Optional("ITBIS3", Get(taxes, DgiiTaxIndicator.ItbisZeroRated) > 0 ? "0" : null),
            Optional("TotalITBIS", totalTax > 0 ? Money(totalTax) : null),
            Optional("TotalITBIS1", Get(taxes, DgiiTaxIndicator.Itbis18Percent) > 0 ? Money(Get(taxes, DgiiTaxIndicator.Itbis18Percent)) : null),
            Optional("TotalITBIS2", Get(taxes, DgiiTaxIndicator.Itbis16Percent) > 0 ? Money(Get(taxes, DgiiTaxIndicator.Itbis16Percent)) : null),
            Optional("TotalITBIS3", Get(taxes, DgiiTaxIndicator.ItbisZeroRated) > 0 ? Money(Get(taxes, DgiiTaxIndicator.ItbisZeroRated)) : null),
            new XElement("MontoTotal", Money(total)),
            Optional("MontoNoFacturable", nonBillable > 0 ? Money(nonBillable) : null));
        var detailItems = new XElement("DetallesItems", draft.Lines.Select((line, index) =>
            new XElement("Item", new XElement("NumeroLinea", index + 1),
                new XElement("IndicadorFacturacion", (int)line.TaxIndicator!.Value),
                new XElement("NombreItem", line.Name.Trim()), new XElement("IndicadorBienoServicio", 1),
                new XElement("CantidadItem", Quantity(line.Quantity)),
                new XElement("PrecioUnitarioItem", UnitPrice(line.UnitPrice)),
                Optional("DescuentoMonto", line.DiscountAmount > 0 ? Money(line.DiscountAmount) : null),
                new XElement("MontoItem", Money(line.NetAmount)))));
        var document = new XDocument(new XElement("ECF", new XElement("Encabezado", new XElement("Version", "1.0"), idDoc,
            issuer, buyer, totals), detailItems, new XElement("FechaHoraFirma", draft.SignatureAt.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture))));

        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false, OmitXmlDeclaration = true }))
            document.Save(writer);
        var xml = Encoding.UTF8.GetString(buffer.ToArray());
        validator.ValidateElectronicFiscalXml(documentType, xml, allowUnsignedDocument: true);
        return xml;
    }

    public DgiiConsumerInvoiceSummary BuildSummary(string signedEcfXml)
    {
        if (string.IsNullOrWhiteSpace(signedEcfXml) || signedEcfXml.Length > 2_000_000)
            throw new DomainException("El e-CF firmado está vacío o supera el máximo permitido.");
        validator.ValidateElectronicFiscalXml("32", signedEcfXml);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = 2_000_000, MaxCharactersFromEntities = 0 };
        XDocument ecf;
        using (var input = new StringReader(signedEcfXml))
        using (var reader = XmlReader.Create(input, settings)) ecf = XDocument.Load(reader);
        var root = ecf.Root ?? throw new DomainException("El XML e-CF firmado no tiene un elemento raíz.");
        var header = Required(root, "Encabezado");
        var idDoc = Required(header, "IdDoc");
        var issuer = Required(header, "Emisor");
        var buyer = Required(header, "Comprador");
        var totals = Required(header, "Totales");
        var signatureValue = root.Descendants().FirstOrDefault(x => x.Name.LocalName == "SignatureValue")?.Value;
        if (string.IsNullOrWhiteSpace(signatureValue) || signatureValue.Length < 6)
            throw new DomainException("No se pudo extraer el código de seguridad de la firma del e-CF.");
        var securityCode = signatureValue[..6];
        var eNcf = Value(idDoc, "eNCF");
        var summary = new XDocument(new XElement("RFCE", new XElement("Encabezado",
            new XElement("Version", "1.0"),
            new XElement("IdDoc", CopyRequired(idDoc, "TipoeCF", "eNCF", "TipoIngresos", "TipoPago"),
                CloneOptional(idDoc, "TablaFormasPago")),
            new XElement("Emisor", CopyRequired(issuer, "RNCEmisor", "RazonSocialEmisor", "FechaEmision")),
            new XElement("Comprador", CloneOptional(buyer, "RNCComprador", "IdentificadorExtranjero", "RazonSocialComprador")),
            new XElement("Totales", CloneOptional(totals, RfceTotals)),
            new XElement("CodigoSeguridadeCF", securityCode))));
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false, OmitXmlDeclaration = true }))
            summary.Save(writer);
        var xml = Encoding.UTF8.GetString(buffer.ToArray());
        validator.ValidateElectronicFiscalXml("RFCE32", xml, allowUnsignedDocument: true);
        return new(xml, securityCode, eNcf);
    }

    private static void Validate(DgiiConsumerInvoiceDraft draft)
    {
        if (draft.DocumentType is not ("31" or "32") || draft.ENcf is null ||
            !System.Text.RegularExpressions.Regex.IsMatch(draft.ENcf, $"^E{draft.DocumentType}\\d{{10}}$"))
            throw new DomainException("El e-NCF debe corresponder a una secuencia E31 o E32 de diez dígitos.");
        if (draft.DocumentType == "31" && (draft.SequenceExpiresAt is null || string.IsNullOrWhiteSpace(draft.BuyerRnc) ||
            string.IsNullOrWhiteSpace(draft.BuyerName) || draft.BuyerName.Trim().Length > 150))
            throw new DomainException("Una factura E31 requiere vigencia del rango, RNC del comprador y razón social o nombre legal.");
        if (draft.DocumentType == "31" && draft.SequenceExpiresAt is { } sequenceExpiresAt &&
            sequenceExpiresAt < DateOnly.FromDateTime(draft.IssuedAt.DateTime))
            throw new DomainException("La secuencia E31 ya no está vigente en la fecha de emisión.");
        if (draft.IssuerLegalName?.Trim().Length is < 2 or > 150 || draft.IssuerAddress?.Trim().Length is < 2 or > 100)
            throw new DomainException("Completa la razón social y dirección fiscal del emisor (hasta 100 caracteres).");
        _ = ValidateFiscalLocation(draft.IssuerProvince, draft.IssuerMunicipality);
        _ = NormalizeRnc(draft.IssuerRnc);
        if (draft.BuyerRnc is not null) _ = NormalizeRnc(draft.BuyerRnc);
        if (draft.BuyerName?.Length > 150 || draft.BuyerAddress?.Length > 100 || draft.BuyerEmail?.Length > 80)
            throw new DomainException("Los datos del comprador exceden los límites del formato DGII.");
        if (draft.IncomeType is not ("01" or "02" or "03" or "04" or "05" or "06"))
            throw new DomainException("Selecciona un tipo de ingreso DGII válido (01 a 06).");
        if (draft.PaymentType is not ("1" or "2")) throw new DomainException("Este flujo de venta admite pago de contado o a crédito; el pago gratuito requiere un tipo de transacción separado.");
        if (draft.Lines is not { Count: > 0 and <= 1000 }) throw new DomainException("El e-CF debe contener entre 1 y 1,000 líneas.");
        if (draft.Payments.Count > 7 || draft.Payments.Any(x => x.Form is not ("1" or "2" or "3" or "4" or "5" or "6" or "7" or "8") || x.Amount < 0))
            throw new DomainException("Las formas de pago no cumplen el formato DGII.");
        foreach (var line in draft.Lines)
        {
            if (string.IsNullOrWhiteSpace(line.Name) || line.Name.Length > 80 || line.Quantity <= 0 ||
                line.Quantity != decimal.Round(line.Quantity, 2, MidpointRounding.AwayFromZero) || line.UnitPrice < 0 ||
                line.DiscountAmount < 0 || line.NetAmount < 0 || line.TaxAmount < 0 || line.TaxIndicator is null)
                throw new DomainException("Cada línea debe tener descripción, cantidad, importes y clasificación fiscal DGII.");
            var expectedTax = decimal.Round(line.NetAmount * line.TaxRate, 2, MidpointRounding.AwayFromZero);
            if (expectedTax != line.TaxAmount || !IndicatorMatchesRate(line.TaxIndicator.Value, line.TaxRate))
                throw new DomainException("La tasa, el impuesto y la clasificación DGII de una línea no coinciden.");
            if (decimal.Round(line.UnitPrice * line.Quantity - line.DiscountAmount, 2, MidpointRounding.AwayFromZero) != line.NetAmount)
                throw new DomainException("El importe neto de una línea no coincide con su precio y descuento.");
        }
        if (draft.Lines.Sum(x => x.NetAmount + x.TaxAmount) >= 250_000m &&
            (string.IsNullOrWhiteSpace(draft.BuyerRnc) || string.IsNullOrWhiteSpace(draft.BuyerName)))
            throw new DomainException("Las facturas de consumo de RD$250,000 o más requieren RNC/cédula y nombre del comprador.");
        if (draft.PaymentType == "1" && draft.Payments.Count == 0)
            throw new DomainException("Un e-CF pagado de contado debe detallar sus formas de pago.");
        var invoiceTotal = draft.Lines.Sum(x => x.NetAmount + x.TaxAmount);
        if (draft.PaymentType == "1" && draft.Payments.Sum(x => x.Amount) != invoiceTotal)
            throw new DomainException("Las formas de pago deben coincidir con el total del e-CF.");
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
            throw new DomainException("El RNC o cédula del comprobante debe tener 9 u 11 dígitos.");
        return digits;
    }

    private static string NormalizePhone(string value)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length != 10) throw new DomainException("El teléfono del emisor debe tener 10 dígitos para e-CF.");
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
    private static string UnitPrice(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);
    private static string Quantity(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static decimal Get(IReadOnlyDictionary<DgiiTaxIndicator, decimal> amounts, DgiiTaxIndicator type) => amounts.GetValueOrDefault(type);
    private static decimal Sum(IReadOnlyDictionary<DgiiTaxIndicator, decimal> amounts, params DgiiTaxIndicator[] types) => types.Sum(x => Get(amounts, x));
    private static XElement Optional(string name, string? value) => string.IsNullOrWhiteSpace(value) ? null! : new XElement(name, value.Trim());
    private static XElement Optional(string name, XElement? value) => value is null ? null! : new XElement(name, value);

    private static XElement Required(XElement parent, string name) => parent.Element(name)
        ?? throw new DomainException($"El e-CF firmado no contiene el elemento requerido {name}.");

    private static string Value(XElement parent, string name) => Required(parent, name).Value;

    private static IEnumerable<XElement> CopyRequired(XElement parent, params string[] names) => names.Select(name => new XElement(Required(parent, name)));

    private static IEnumerable<XElement> CloneOptional(XElement parent, params string[] names) => names
        .Select(name => parent.Element(name)).Where(element => element is not null).Select(element => new XElement(element!));
}
