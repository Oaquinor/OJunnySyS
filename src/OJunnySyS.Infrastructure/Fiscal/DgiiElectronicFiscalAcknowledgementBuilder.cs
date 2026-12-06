using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Fiscal;

/// <summary>Builds the official ARECF acknowledgement returned to an e-CF issuer.</summary>
public sealed partial class DgiiElectronicFiscalAcknowledgementBuilder(DgiiElectronicFiscalXmlValidator validator)
    : IDgiiElectronicFiscalAcknowledgementBuilder
{
    public string Build(DgiiElectronicFiscalAcknowledgementDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (!RncPattern().IsMatch(draft.IssuerRnc) || !RncPattern().IsMatch(draft.BuyerRnc))
            throw new DomainException("El RNC del emisor y el comprador debe contener 9 u 11 dígitos.");
        if (!ElectronicNcfPattern().IsMatch(draft.ElectronicNcf))
            throw new DomainException("El e-NCF recibido no tiene el formato de 13 caracteres esperado.");
        if (draft.WasReceived && draft.RejectionReasonCode is not null)
            throw new DomainException("Un e-CF recibido no puede incluir un motivo de no recepción.");
        if (!draft.WasReceived && draft.RejectionReasonCode is not (>= 1 and <= 4))
            throw new DomainException("Selecciona un motivo válido para el e-CF no recibido.");

        var detail = new XElement("DetalleAcusedeRecibo",
            new XElement("Version", "1.0"),
            new XElement("RNCEmisor", draft.IssuerRnc),
            new XElement("RNCComprador", draft.BuyerRnc),
            new XElement("eNCF", draft.ElectronicNcf),
            new XElement("Estado", draft.WasReceived ? "0" : "1"));
        if (draft.RejectionReasonCode is { } reasonCode)
            detail.Add(new XElement("CodigoMotivoNoRecibido", reasonCode.ToString(CultureInfo.InvariantCulture)));
        detail.Add(new XElement("FechaHoraAcuseRecibo", draft.AcknowledgedAt.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture)));

        var xml = new XDocument(new XElement("ARECF", detail)).ToString(SaveOptions.DisableFormatting);
        validator.ValidateElectronicFiscalXml("ARECF", xml, allowUnsignedDocument: true);
        return xml;
    }

    [GeneratedRegex("^(?:\\d{9}|\\d{11})$", RegexOptions.CultureInvariant)]
    private static partial Regex RncPattern();

    [GeneratedRegex("^E(?:31|32|33|34|41|43|44|45|46|47)\\d{10}$", RegexOptions.CultureInvariant)]
    private static partial Regex ElectronicNcfPattern();
}
