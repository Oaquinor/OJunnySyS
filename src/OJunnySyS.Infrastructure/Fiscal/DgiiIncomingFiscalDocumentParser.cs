using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Fiscal;

/// <summary>Validates incoming e-CF/ACECF structure and extracts tenant-routing fields.</summary>
public sealed partial class DgiiIncomingFiscalDocumentParser(DgiiElectronicFiscalXmlValidator validator,
    IDgiiIncomingFiscalSignatureVerifier signatureVerifier)
    : IDgiiIncomingFiscalDocumentParser
{
    private static readonly XName SignatureName = XName.Get("Signature", "http://www.w3.org/2000/09/xmldsig#");

    public DgiiIncomingFiscalDocument Parse(string signedXml)
    {
        if (string.IsNullOrWhiteSpace(signedXml) || signedXml.Length > 2_000_000)
            throw new DomainException("El XML fiscal recibido está vacío o supera el máximo de 2 MB.");

        XDocument document;
        try
        {
            using var input = new StringReader(signedXml);
            using var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 2_000_000,
                MaxCharactersFromEntities = 0
            });
            document = XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            throw new DomainException($"El XML fiscal recibido no es válido: línea {ex.LineNumber}, posición {ex.LinePosition}.");
        }

        var root = document.Root ?? throw new DomainException("El XML fiscal recibido no tiene una etiqueta raíz.");
        if (root.Elements(SignatureName).Count() != 1)
            throw new DomainException("El documento recibido debe incluir una firma digital XML en su raíz.");

        if (root.Name.LocalName.Equals("ECF", StringComparison.OrdinalIgnoreCase))
        {
            var header = RequiredChild(root, "Encabezado");
            var id = RequiredChild(header, "IdDoc");
            var issuer = RequiredChild(header, "Emisor");
            var buyer = RequiredChild(header, "Comprador");
            var documentType = RequiredValue(id, "TipoeCF");
            if (!ElectronicFiscalDocumentTypes.IsSupported(documentType))
                throw new DomainException("El tipo del e-CF recibido no es compatible.");
            if (documentType is "32" or "41" or "43" or "45" or "46" or "47")
                throw new DomainException("Este tipo de e-CF no se envía al servicio de recepción de otro contribuyente.");
            var issuerRnc = ValidateRnc(RequiredValue(issuer, "RNCEmisor"));
            var buyerRnc = ValidateRnc(RequiredValue(buyer, "RNCComprador"));
            var electronicNcf = ValidateENcf(RequiredValue(id, "eNCF"), documentType);
            validator.ValidateElectronicFiscalXml(documentType, signedXml);
            signatureVerifier.Verify(signedXml, issuerRnc);
            return new(documentType, issuerRnc, buyerRnc, electronicNcf, null);
        }

        if (root.Name.LocalName.Equals("ACECF", StringComparison.OrdinalIgnoreCase))
        {
            var detail = RequiredChild(root, "DetalleAprobacionComercial");
            var issuerRnc = ValidateRnc(RequiredValue(detail, "RNCEmisor"));
            var buyerRnc = ValidateRnc(RequiredValue(detail, "RNCComprador"));
            var electronicNcf = RequiredValue(detail, "eNCF");
            if (!ENcfPattern().IsMatch(electronicNcf)) throw new DomainException("El e-NCF de la aprobación comercial no es válido.");
            if (electronicNcf[1..3] is "32" or "41" or "43" or "46" or "47")
                throw new DomainException("Este tipo de e-CF no admite aprobación comercial remitida al emisor.");
            if (!int.TryParse(RequiredValue(detail, "Estado"), out var state) || state is not (1 or 2))
                throw new DomainException("El estado de la aprobación comercial debe ser 1 o 2.");
            validator.ValidateElectronicFiscalXml("ACECF", signedXml);
            signatureVerifier.Verify(signedXml, buyerRnc);
            return new("ACECF", issuerRnc, buyerRnc, electronicNcf, state);
        }

        throw new DomainException("Solo se reciben documentos e-CF o aprobaciones comerciales ACECF.");
    }

    private static XElement RequiredChild(XElement parent, string localName)
    {
        var matches = parent.Elements()
            .Where(element => element.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))
            .Take(2).ToArray();
        if (matches.Length == 0)
            throw new DomainException($"El XML fiscal recibido no incluye el elemento {localName} requerido.");
        if (matches.Length != 1)
            throw new DomainException($"El XML fiscal recibido contiene más de un elemento {localName}.");
        return matches[0];
    }

    private static string RequiredValue(XElement parent, string localName)
    {
        var value = RequiredChild(parent, localName).Value.Trim();
        return string.IsNullOrWhiteSpace(value)
            ? throw new DomainException($"El elemento {localName} no puede estar vacío.")
            : value;
    }

    private static string ValidateRnc(string value) => RncPattern().IsMatch(value)
        ? value
        : throw new DomainException("El RNC del documento recibido no tiene un formato válido.");

    private static string ValidateENcf(string value, string documentType) =>
        string.Equals(value[..Math.Min(value.Length, 3)], $"E{documentType}", StringComparison.Ordinal) && ENcfPattern().IsMatch(value)
            ? value
            : throw new DomainException("El e-NCF no corresponde al tipo indicado en el encabezado.");

    [GeneratedRegex("^(?:\\d{9}|\\d{11})$", RegexOptions.CultureInvariant)]
    private static partial Regex RncPattern();

    [GeneratedRegex("^E(?:31|32|33|34|41|43|44|45|46|47)\\d{10}$", RegexOptions.CultureInvariant)]
    private static partial Regex ENcfPattern();
}
