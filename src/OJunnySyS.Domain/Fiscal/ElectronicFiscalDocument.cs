using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Fiscal;

public enum ElectronicFiscalDocumentStatus
{
    Prepared,
    Signed,
    Submitted,
    Processing,
    Accepted,
    AcceptedWithObservations,
    Rejected,
    Failed
}

/// <summary>Tenant-owned immutable fiscal payload and DGII transmission history anchor.</summary>
public sealed class ElectronicFiscalDocument : TenantEntity
{
    private ElectronicFiscalDocument() { }

    public ElectronicFiscalDocument(Guid tenantId, Guid saleId, string documentType, string eNcf,
        string unsignedXml, DateTimeOffset issuedAtUtc) : base(tenantId)
    {
        if (saleId == Guid.Empty) throw new DomainException("La venta asociada al e-CF es obligatoria.");
        if (documentType is not ("31" or "32" or "33" or "34" or "41" or "43" or "44" or "45" or "46" or "47"))
            throw new DomainException("El tipo de e-CF no está admitido.");
        if (string.IsNullOrWhiteSpace(eNcf) || !System.Text.RegularExpressions.Regex.IsMatch(eNcf, $"^E{documentType}\\d{{10}}$"))
            throw new DomainException("El e-NCF no tiene el formato esperado para el tipo seleccionado.");
        if (string.IsNullOrWhiteSpace(unsignedXml) || unsignedXml.Length > 2_000_000)
            throw new DomainException("El XML fiscal está vacío o supera el tamaño permitido.");
        SaleId = saleId;
        DocumentType = documentType;
        ENcf = eNcf;
        UnsignedXml = unsignedXml;
        IssuedAtUtc = issuedAtUtc.ToUniversalTime();
        Status = ElectronicFiscalDocumentStatus.Prepared;
    }

    public Guid SaleId { get; private set; }
    public string DocumentType { get; private set; } = string.Empty;
    public string ENcf { get; private set; } = string.Empty;
    public DateTimeOffset IssuedAtUtc { get; private set; }
    public string UnsignedXml { get; private set; } = string.Empty;
    public string? SignedXml { get; private set; }
    public string? TrackId { get; private set; }
    public string Environment { get; private set; } = "test";
    public ElectronicFiscalDocumentStatus Status { get; private set; }
    public string? ResponseCode { get; private set; }
    public string? ResponseMessage { get; private set; }
    public DateTimeOffset? SubmittedAtUtc { get; private set; }
    public int SubmissionAttempts { get; private set; }

    public void RecordSignature(string signedXml)
    {
        if (Status != ElectronicFiscalDocumentStatus.Prepared) throw new DomainException("Solo se puede firmar un e-CF preparado.");
        if (string.IsNullOrWhiteSpace(signedXml) || signedXml.Length > 2_000_000)
            throw new DomainException("El XML firmado está vacío o supera el tamaño permitido.");
        SignedXml = signedXml;
        Status = ElectronicFiscalDocumentStatus.Signed;
        MarkUpdated();
    }

    public void RecordSubmission(string environment, string? trackId, string? responseCode, string? responseMessage,
        DateTimeOffset submittedAtUtc)
    {
        if (Status is not (ElectronicFiscalDocumentStatus.Signed or ElectronicFiscalDocumentStatus.Failed))
            throw new DomainException("El e-CF debe estar firmado y sin un envío pendiente antes de transmitirlo.");
        if (SignedXml is null) throw new DomainException("No se puede transmitir un e-CF sin firma digital.");
        if (environment is not ("test" or "certification" or "production")) throw new DomainException("El ambiente DGII no es válido.");
        if (trackId?.Length > 120 || responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera el tamaño permitido.");
        Environment = environment;
        TrackId = string.IsNullOrWhiteSpace(trackId) ? null : trackId.Trim();
        ResponseCode = string.IsNullOrWhiteSpace(responseCode) ? null : responseCode.Trim();
        ResponseMessage = string.IsNullOrWhiteSpace(responseMessage) ? null : responseMessage.Trim();
        SubmittedAtUtc = submittedAtUtc.ToUniversalTime();
        SubmissionAttempts++;
        Status = TrackId is null ? ElectronicFiscalDocumentStatus.Failed : ElectronicFiscalDocumentStatus.Submitted;
        MarkUpdated();
    }

    public void RecordDgiiStatus(ElectronicFiscalDocumentStatus status, string? responseCode, string? responseMessage)
    {
        if (TrackId is null || Status is not (ElectronicFiscalDocumentStatus.Submitted or ElectronicFiscalDocumentStatus.Processing))
            throw new DomainException("Solo se puede consultar el resultado de un envío DGII con TrackId pendiente.");
        if (status is not (ElectronicFiscalDocumentStatus.Processing or ElectronicFiscalDocumentStatus.Accepted or
            ElectronicFiscalDocumentStatus.AcceptedWithObservations or ElectronicFiscalDocumentStatus.Rejected))
            throw new DomainException("El estado devuelto por DGII no es válido.");
        if (responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera el tamaño permitido.");
        Status = status;
        ResponseCode = responseCode?.Trim();
        ResponseMessage = responseMessage?.Trim();
        MarkUpdated();
    }
}
