using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Fiscal;

/// <summary>Verified fiscal messages received for a tenant, retained for audit and idempotent callbacks.</summary>
public sealed class ReceivedElectronicFiscalDocument : TenantEntity
{
    private ReceivedElectronicFiscalDocument() { }

    public ReceivedElectronicFiscalDocument(Guid tenantId, string documentType, string issuerRnc, string buyerRnc,
        string electronicNcf, int? commercialState, string xmlSha256, string signedXml,
        string? signedAcknowledgementXml, DateTimeOffset receivedAtUtc,
        Guid? relatedIssuedDocumentId = null) : base(tenantId)
    {
        if (documentType is not ("31" or "33" or "34" or "44" or "ACECF"))
            throw new DomainException("El tipo de documento fiscal recibido no es válido.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(issuerRnc, "^(?:\\d{9}|\\d{11})$") ||
            !System.Text.RegularExpressions.Regex.IsMatch(buyerRnc, "^(?:\\d{9}|\\d{11})$"))
            throw new DomainException("Los RNC del documento recibido no son válidos.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(electronicNcf, "^E(?:31|32|33|34|41|43|44|45|46|47)\\d{10}$"))
            throw new DomainException("El e-NCF del documento recibido no es válido.");
        if (documentType == "ACECF" != commercialState.HasValue || commercialState is not (null or 1 or 2))
            throw new DomainException("El estado comercial no coincide con el tipo de documento recibido.");
        if ((documentType == "ACECF") != relatedIssuedDocumentId.HasValue)
            throw new DomainException("La aprobación comercial debe vincularse al e-CF emitido que está aprobando.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(xmlSha256, "^[A-F0-9]{64}$") ||
            string.IsNullOrWhiteSpace(signedXml) || signedXml.Length > 2_000_000 ||
            signedAcknowledgementXml?.Length > 2_000_000)
            throw new DomainException("El XML recibido o su huella superan el formato permitido.");

        DocumentType = documentType;
        IssuerRnc = issuerRnc;
        BuyerRnc = buyerRnc;
        ElectronicNcf = electronicNcf;
        CommercialState = commercialState;
        XmlSha256 = xmlSha256;
        SignedXml = signedXml;
        SignedAcknowledgementXml = signedAcknowledgementXml;
        ReceivedAtUtc = receivedAtUtc.ToUniversalTime();
        RelatedIssuedDocumentId = relatedIssuedDocumentId;
    }

    public string DocumentType { get; private set; } = string.Empty;
    public string IssuerRnc { get; private set; } = string.Empty;
    public string BuyerRnc { get; private set; } = string.Empty;
    public string ElectronicNcf { get; private set; } = string.Empty;
    public int? CommercialState { get; private set; }
    public string XmlSha256 { get; private set; } = string.Empty;
    public string SignedXml { get; private set; } = string.Empty;
    public string? SignedAcknowledgementXml { get; private set; }
    public DateTimeOffset ReceivedAtUtc { get; private set; }
    public Guid? RelatedIssuedDocumentId { get; private set; }
}
