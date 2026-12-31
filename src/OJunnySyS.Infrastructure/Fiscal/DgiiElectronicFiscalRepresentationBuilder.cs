using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using QRCoder;

namespace OJunnySyS.Infrastructure.Fiscal;

/// <summary>Builds the locally generated DGII verification timbre for a signed fiscal document.</summary>
public sealed class DgiiElectronicFiscalRepresentationBuilder(IElectronicFiscalLocationCatalog locations) : IDgiiElectronicFiscalRepresentationBuilder
{
    private static string TimbreUrl(bool summary, string environment)
    {
        var prefix = environment switch
        {
            "test" => "testecf",
            "certification" => "certecf",
            "production" => summary ? "eCF" : "ecf",
            _ => throw new DomainException("El ambiente del comprobante no admite una consulta de timbre.")
        };
        return summary ? $"https://fc.dgii.gov.do/{prefix}/ConsultaTimbreFC" : $"https://ecf.dgii.gov.do/{prefix}/ConsultaTimbre";
    }

    public ElectronicFiscalRepresentationDto Build(string signedXml, string documentType, bool isConsumerSummary, string environment = "production")
    {
        if (string.IsNullOrWhiteSpace(signedXml) || signedXml.Length > 2_000_000)
            throw new DomainException("El e-CF firmado está vacío o supera el máximo permitido.");
        if (documentType is not ("31" or "32" or "34") || (isConsumerSummary && documentType != "32"))
            throw new DomainException("El tipo de e-CF no admite esta representación impresa.");

        var xml = ParseXml(signedXml);
        var header = Required(xml, "Encabezado");
        var issuer = Required(header, "Emisor");
        var idDoc = Required(header, "IdDoc");
        var totals = Required(header, "Totales");
        var signature = xml.Descendants().FirstOrDefault(x => x.Name.LocalName == "SignatureValue")?.Value.Trim();
        if (string.IsNullOrWhiteSpace(signature) || signature.Length < 6)
            throw new DomainException("La firma del e-CF no contiene el código de seguridad requerido por DGII.");

        var issuerRnc = Value(issuer, "RNCEmisor");
        var buyer = header.Elements().FirstOrDefault(x => x.Name.LocalName == "Comprador");
        var buyerRnc = OptionalValue(buyer, "RNCComprador") ?? OptionalValue(buyer, "IdentificadorExtranjero") ?? string.Empty;
        var eNcf = Value(idDoc, "eNCF");
        var issueDateText = Value(issuer, "FechaEmision");
        var issueDate = DateOnly.ParseExact(issueDateText, "dd-MM-yyyy", CultureInfo.InvariantCulture);
        var signatureDate = Value(xml, "FechaHoraFirma");
        _ = DateTime.ParseExact(signatureDate, "dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        var modifiedENcf = documentType == "34"
            ? Value(Required(xml, "InformacionReferencia"), "NCFModificado")
            : null;
        var total = decimal.Parse(Value(totals, "MontoTotal"), NumberStyles.Number, CultureInfo.InvariantCulture)
            .ToString("0.00", CultureInfo.InvariantCulture);
        var documentTitle = documentType switch
        {
            "31" => "Factura de Crédito Fiscal Electrónica",
            "32" => "Factura de Consumo Electrónica",
            "34" => "Nota de Crédito Electrónica",
            _ => throw new DomainException("El tipo de e-CF no admite esta representación impresa.")
        };
        var lines = xml.Descendants().FirstOrDefault(x => x.Name.LocalName == "DetallesItems")?.Elements()
            .Where(x => x.Name.LocalName == "Item").Select((item, index) => MapLine(item, index + 1)).ToArray() ?? [];
        if (lines.Length == 0) throw new DomainException("El e-CF firmado no contiene bienes o servicios para imprimir.");
        var references = xml.Descendants().FirstOrDefault(x => x.Name.LocalName == "InformacionReferencia");
        var modificationCode = OptionalValue(references, "CodigoModificacion");
        var modificationDescription = modificationCode switch
        {
            "1" => "Anula el comprobante modificado",
            "2" => "Corrige el texto del comprobante modificado",
            "3" => "Corrige montos del comprobante modificado",
            "4" => "Reemplaza comprobante emitido en contingencia",
            _ => null
        };
        var securityCode = signature[..6];

        var query = isConsumerSummary
            ? new Dictionary<string, string>
            {
                ["RNCEmisor"] = issuerRnc,
                ["ENCF"] = eNcf,
                ["MontoTotal"] = total,
                ["CodigoSeguridad"] = securityCode
            }
            : new Dictionary<string, string>
            {
                ["RncEmisor"] = issuerRnc,
                ["RncComprador"] = buyerRnc,
                ["ENCF"] = eNcf,
                ["FechaEmision"] = issueDateText,
                ["MontoTotal"] = total,
                ["FechaFirma"] = signatureDate,
                ["CodigoSeguridad"] = securityCode
            };
        var baseUrl = TimbreUrl(isConsumerSummary, environment);
        var queryUrl = baseUrl + "?" + string.Join("&", query.Select(x =>
            $"{x.Key}={Uri.EscapeDataString(x.Value)}"));

        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(queryUrl, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(qrData).GetGraphic(5);
        var dataUri = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        return new(dataUri, queryUrl, securityCode, signatureDate, issueDate, modifiedENcf, documentTitle,
            Value(issuer, "RazonSocialEmisor"), issuerRnc, Value(issuer, "DireccionEmisor"),
            Value(issuer, "Municipio"), locations.GetName(Value(issuer, "Municipio")),
            Value(issuer, "Provincia"), locations.GetName(Value(issuer, "Provincia")),
            OptionalValue(buyer, "RazonSocialComprador"), string.IsNullOrEmpty(buyerRnc) ? null : buyerRnc,
            OptionalValue(buyer, "DireccionComprador"),
            OptionalValue(idDoc, "FechaVencimientoSecuencia") is { } expiry
                ? DateOnly.ParseExact(expiry, "dd-MM-yyyy", CultureInfo.InvariantCulture) : null,
            OptionalDecimal(totals, "MontoGravadoTotal"), OptionalDecimal(totals, "MontoExento"),
            OptionalDecimal(totals, "TotalITBIS"), decimal.Parse(total, CultureInfo.InvariantCulture), lines,
            modificationDescription);
    }

    private static ElectronicFiscalRepresentationLineDto MapLine(XElement item, int index)
    {
        var quantity = ParseRequiredDecimal(item, "CantidadItem");
        var unitPrice = ParseRequiredDecimal(item, "PrecioUnitarioItem");
        var net = ParseRequiredDecimal(item, "MontoItem");
        var discount = OptionalDecimal(item, "DescuentoMonto");
        var billingIndicator = OptionalValue(item, "IndicadorFacturacion");
        var taxRate = billingIndicator switch { "1" => .18m, "2" => .16m, _ => 0m };
        var tax = decimal.Round(net * taxRate, 2, MidpointRounding.AwayFromZero);
        return new(index, Value(item, "NombreItem"), OptionalValue(item, "UnidadMedida"), quantity,
            unitPrice, discount, tax, net, billingIndicator == "4",
            int.TryParse(billingIndicator, NumberStyles.None, CultureInfo.InvariantCulture, out var indicator) ? indicator : 0);
    }

    private static decimal ParseRequiredDecimal(XElement element, string name) =>
        decimal.Parse(Value(element, name), NumberStyles.Number, CultureInfo.InvariantCulture);

    private static decimal OptionalDecimal(XElement element, string name) =>
        OptionalValue(element, name) is { } value
            ? decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture)
            : 0m;

    private static XElement ParseXml(string xml)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 2_000_000,
            MaxCharactersFromEntities = 0
        };
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(input, settings);
        return XDocument.Load(reader).Root ?? throw new DomainException("El e-CF firmado no contiene una raíz XML.");
    }

    private static XElement Required(XElement element, string name) => element.Elements()
        .FirstOrDefault(x => x.Name.LocalName == name)
        ?? throw new DomainException($"El e-CF firmado no contiene {name}.");

    private static string Value(XElement? element, string name)
    {
        var value = OptionalValue(element, name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new DomainException($"El e-CF firmado no contiene {name}.")
            : value;
    }

    private static string? OptionalValue(XElement? element, string name)
    {
        var value = element?.Elements().FirstOrDefault(x => x.Name.LocalName == name)?.Value.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
