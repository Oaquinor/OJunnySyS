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
    Failed,
    SubmissionUnknown
}

/// <summary>Tenant-owned immutable fiscal payload and DGII transmission history anchor.</summary>
public sealed class ElectronicFiscalDocument : TenantEntity
{
    private ElectronicFiscalDocument() { }

    public ElectronicFiscalDocument(Guid tenantId, Guid saleId, string documentType, string eNcf,
        string unsignedXml, DateTimeOffset issuedAtUtc, bool isConsumerSummary = false, Guid? saleReturnId = null) : base(tenantId)
    {
        if (saleId == Guid.Empty) throw new DomainException("La venta asociada al e-CF es obligatoria.");
        if (saleReturnId == Guid.Empty || (saleReturnId is not null && isConsumerSummary))
            throw new DomainException("La devolución asociada a un e-CF no es válida.");
        if (documentType is not ("31" or "32" or "33" or "34" or "41" or "43" or "44" or "45" or "46" or "47"))
            throw new DomainException("El tipo de e-CF no está admitido.");
        if ((isConsumerSummary && documentType != "32") || (saleReturnId is not null && documentType != "34") ||
            (documentType == "34" && saleReturnId is null))
            throw new DomainException("La clase de documento e-CF no coincide con su flujo de emisión.");
        if (string.IsNullOrWhiteSpace(eNcf) || !System.Text.RegularExpressions.Regex.IsMatch(eNcf, $"^E{documentType}\\d{{10}}$"))
            throw new DomainException("El e-NCF no tiene el formato esperado para el tipo seleccionado.");
        if (string.IsNullOrWhiteSpace(unsignedXml) || unsignedXml.Length > 2_000_000)
            throw new DomainException("El XML fiscal está vacío o supera el tamaño permitido.");
        SaleId = saleId;
        SaleReturnId = saleReturnId;
        DocumentType = documentType;
        ENcf = eNcf;
        UnsignedXml = unsignedXml;
        IssuedAtUtc = issuedAtUtc.ToUniversalTime();
        IsConsumerSummary = isConsumerSummary;
        Status = ElectronicFiscalDocumentStatus.Prepared;
    }

    public Guid SaleId { get; private set; }
    public Guid? SaleReturnId { get; private set; }
    public string DocumentType { get; private set; } = string.Empty;
    public string ENcf { get; private set; } = string.Empty;
    public DateTimeOffset IssuedAtUtc { get; private set; }
    public bool IsConsumerSummary { get; private set; }
    public string UnsignedXml { get; private set; } = string.Empty;
    public string? SignedXml { get; private set; }
    public string? SubmissionXml { get; private set; }
    public string? TrackId { get; private set; }
    public string Environment { get; private set; } = "test";
    public ElectronicFiscalDocumentStatus Status { get; private set; }
    public string? ResponseCode { get; private set; }
    public string? ResponseMessage { get; private set; }
    public DateTimeOffset? SubmittedAtUtc { get; private set; }
    public int SubmissionAttempts { get; private set; }

    public void RecordSignature(string signedXml, string? submissionXml = null)
    {
        if (Status != ElectronicFiscalDocumentStatus.Prepared) throw new DomainException("Solo se puede firmar un e-CF preparado.");
        if (string.IsNullOrWhiteSpace(signedXml) || signedXml.Length > 2_000_000)
            throw new DomainException("El XML firmado está vacío o supera el tamaño permitido.");
        if (submissionXml?.Length > 2_000_000 || (IsConsumerSummary && string.IsNullOrWhiteSpace(submissionXml)) ||
            (!IsConsumerSummary && submissionXml is not null))
            throw new DomainException("El XML de envío no coincide con la ruta e-CF seleccionada.");
        SignedXml = signedXml;
        SubmissionXml = submissionXml;
        Status = ElectronicFiscalDocumentStatus.Signed;
        MarkUpdated();
    }

    public void BeginSubmission()
    {
        if (Status != ElectronicFiscalDocumentStatus.Signed || SignedXml is null || (IsConsumerSummary && SubmissionXml is null))
            throw new DomainException("El e-CF firmado no está listo para enviarse o ya se intentó transmitir.");
        Status = ElectronicFiscalDocumentStatus.Processing;
        SubmissionAttempts++;
        SubmittedAtUtc = DateTimeOffset.UtcNow;
        MarkUpdated();
    }

    public void RecordTransmissionUnknown(string environment, string message)
    {
        if (Status != ElectronicFiscalDocumentStatus.Processing)
            throw new DomainException("No hay un envío DGII pendiente de reconciliación.");
        Environment = NormalizeEnvironment(environment);
        ResponseMessage = NormalizeMessage(message);
        Status = ElectronicFiscalDocumentStatus.SubmissionUnknown;
        MarkUpdated();
    }

    public void RecordSubmission(string environment, string? trackId, string? responseCode, string? responseMessage,
        DateTimeOffset submittedAtUtc)
    {
        if (Status != ElectronicFiscalDocumentStatus.Processing)
            throw new DomainException("El e-CF debe estar firmado y sin un envío pendiente antes de transmitirlo.");
        if (SignedXml is null) throw new DomainException("No se puede transmitir un e-CF sin firma digital.");
        Environment = NormalizeEnvironment(environment);
        if (trackId?.Length > 120 || responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera el tamaño permitido.");
        TrackId = string.IsNullOrWhiteSpace(trackId) ? null : trackId.Trim();
        ResponseCode = string.IsNullOrWhiteSpace(responseCode) ? null : responseCode.Trim();
        ResponseMessage = string.IsNullOrWhiteSpace(responseMessage) ? null : responseMessage.Trim();
        SubmittedAtUtc = submittedAtUtc.ToUniversalTime();
        if (TrackId is null)
        {
            Status = ElectronicFiscalDocumentStatus.SubmissionUnknown;
            ResponseMessage ??= "DGII no confirmó un TrackId; reconcilia el comprobante antes de volver a enviar.";
        }
        else Status = ElectronicFiscalDocumentStatus.Submitted;
        MarkUpdated();
    }

    public void RecordConsumerSummaryResult(string environment, string? returnedENcf, string? responseCode,
        string? responseStatus, string? responseMessage, bool? sequenceUsed, DateTimeOffset submittedAtUtc)
    {
        if (!IsConsumerSummary || Status != ElectronicFiscalDocumentStatus.Processing)
            throw new DomainException("El resultado síncrono no corresponde a una transmisión RFCE pendiente.");
        if (!string.Equals(returnedENcf, ENcf, StringComparison.Ordinal))
            throw new DomainException("El e-NCF devuelto por DGII no coincide con el resumen enviado.");
        Environment = NormalizeEnvironment(environment);
        if (responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera el tamaño permitido.");
        ResponseCode = string.IsNullOrWhiteSpace(responseCode) ? null : responseCode.Trim();
        ResponseMessage = string.IsNullOrWhiteSpace(responseMessage) ? null : responseMessage.Trim();
        SubmittedAtUtc = submittedAtUtc.ToUniversalTime();
        SequenceUsed = sequenceUsed;
        Status = responseStatus?.Trim().ToLowerInvariant() switch
        {
            "aceptado" => ElectronicFiscalDocumentStatus.Accepted,
            "aceptado condicional" or "aceptado con observaciones" => ElectronicFiscalDocumentStatus.AcceptedWithObservations,
            "rechazado" => ElectronicFiscalDocumentStatus.Rejected,
            _ => ElectronicFiscalDocumentStatus.SubmissionUnknown
        };
        if (Status == ElectronicFiscalDocumentStatus.SubmissionUnknown && string.IsNullOrWhiteSpace(ResponseMessage))
            ResponseMessage = "DGII no devolvió un estado RFCE final; reconcilia el resumen antes de reintentar.";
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

    public void RecordRecoveredTrack(string trackId, ElectronicFiscalDocumentStatus status, string? responseCode,
        string? responseMessage, bool? sequenceUsed)
    {
        if (Status != ElectronicFiscalDocumentStatus.SubmissionUnknown || TrackId is not null || IsConsumerSummary)
            throw new DomainException("Solo se puede recuperar el TrackId de una transmisión e-CF incierta y sin respuesta registrada.");
        if (string.IsNullOrWhiteSpace(trackId) || trackId.Trim().Length > 120)
            throw new DomainException("El TrackId recuperado no es válido.");
        if (status is not (ElectronicFiscalDocumentStatus.Processing or ElectronicFiscalDocumentStatus.Accepted or
            ElectronicFiscalDocumentStatus.AcceptedWithObservations or ElectronicFiscalDocumentStatus.Rejected))
            throw new DomainException("DGII no confirmó un estado válido para el TrackId recuperado.");
        if (responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera el tamaño permitido.");

        TrackId = trackId.Trim();
        Status = status;
        ResponseCode = string.IsNullOrWhiteSpace(responseCode) ? null : responseCode.Trim();
        ResponseMessage = string.IsNullOrWhiteSpace(responseMessage) ? null : responseMessage.Trim();
        SequenceUsed = sequenceUsed;
        MarkUpdated();
    }

    private static string NormalizeEnvironment(string environment) => environment is "test" or "certification" or "production"
        ? environment : throw new DomainException("El ambiente DGII no es válido.");

    private static string NormalizeMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return "No se confirmó el resultado del envío; reconcilia el comprobante antes de volver a transmitirlo.";
        return message.Length <= 2000 ? message.Trim() : message[..2000].Trim();
    }

    public bool? SequenceUsed { get; private set; }
}
