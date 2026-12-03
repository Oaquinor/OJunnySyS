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
public sealed class DgiiElectronicFiscalRepresentationBuilder : IDgiiElectronicFiscalRepresentationBuilder
{
    private const string StandardTimbreUrl = "https://ecf.dgii.gov.do/ecf/ConsultaTimbre";
    private const string ConsumerSummaryTimbreUrl = "https://fc.dgii.gov.do/eCF/ConsultaTimbreFC";

    public ElectronicFiscalRepresentationDto Build(string signedXml, string documentType, bool isConsumerSummary)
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
        var buyerRnc = OptionalValue(header.Element("Comprador"), "RNCComprador") ?? string.Empty;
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
        var baseUrl = isConsumerSummary ? ConsumerSummaryTimbreUrl : StandardTimbreUrl;
        var queryUrl = baseUrl + "?" + string.Join("&", query.Select(x =>
            $"{x.Key}={Uri.EscapeDataString(x.Value)}"));

        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(queryUrl, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(qrData).GetGraphic(5);
        var dataUri = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        return new(dataUri, queryUrl, securityCode, signatureDate, issueDate, modifiedENcf);
    }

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
