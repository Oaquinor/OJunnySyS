using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Fiscal;

public enum ElectronicFiscalCertificationStatus
{
    Prepared,
    Submitted,
    Processing,
    Accepted,
    AcceptedWithObservations,
    Rejected,
    Failed
}

/// <summary>Tenant-scoped audit of a DGII certification scenario. XML payloads and certificate secrets are not retained.</summary>
public sealed class ElectronicFiscalCertificationAttempt : TenantEntity
{
    private ElectronicFiscalCertificationAttempt() { }

    public ElectronicFiscalCertificationAttempt(Guid tenantId, string scenarioName, string documentType,
        string xmlSha256, Guid submittedByUserId) : base(tenantId)
    {
        ScenarioName = NormalizeScenarioName(scenarioName);
        if (!ElectronicFiscalDocumentTypes.IsSupported(documentType) && documentType != "ACECF")
            throw new DomainException("El tipo de e-CF del escenario no está admitido.");
        if (string.IsNullOrWhiteSpace(xmlSha256) || xmlSha256.Length != 64 || !xmlSha256.All(Uri.IsHexDigit))
            throw new DomainException("La huella SHA-256 del XML no es válida.");
        if (submittedByUserId == Guid.Empty) throw new DomainException("El usuario responsable del escenario es obligatorio.");
        DocumentType = documentType;
        XmlSha256 = xmlSha256.ToUpperInvariant();
        SubmittedByUserId = submittedByUserId;
        Status = ElectronicFiscalCertificationStatus.Prepared;
    }

    public string ScenarioName { get; private set; } = string.Empty;
    public string DocumentType { get; private set; } = string.Empty;
    public string XmlSha256 { get; private set; } = string.Empty;
    public Guid SubmittedByUserId { get; private set; }
    public string? TrackId { get; private set; }
    public string? ResponseCode { get; private set; }
    public string? ResponseMessage { get; private set; }
    public ElectronicFiscalCertificationStatus Status { get; private set; }
    public long Revision { get; private set; }
    public int SubmissionAttempts { get; private set; }
    public DateTimeOffset? SubmittedAtUtc { get; private set; }
    public DateTimeOffset? LastCheckedAtUtc { get; private set; }

    public void RecordSubmission(string? trackId, string? responseCode, string? responseMessage, DateTimeOffset occurredAtUtc)
    {
        if (Status is not (ElectronicFiscalCertificationStatus.Prepared or ElectronicFiscalCertificationStatus.Failed))
            throw new DomainException("El escenario ya tiene un envío pendiente o una respuesta final.");
        if (trackId?.Length > 120 || responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera los límites permitidos.");
        TrackId = string.IsNullOrWhiteSpace(trackId) ? null : trackId.Trim();
        ResponseCode = NormalizeOptional(responseCode);
        ResponseMessage = NormalizeOptional(responseMessage);
        SubmittedAtUtc = occurredAtUtc.ToUniversalTime();
        SubmissionAttempts++;
        Status = TrackId is null ? ElectronicFiscalCertificationStatus.Failed : ElectronicFiscalCertificationStatus.Submitted;
        Revision++;
        MarkUpdated();
    }

    public void RecordTransportFailure(string safeMessage)
    {
        if (Status != ElectronicFiscalCertificationStatus.Prepared)
            throw new DomainException("El escenario ya no está listo para registrar un fallo de transporte.");
        ResponseMessage = string.IsNullOrWhiteSpace(safeMessage) ? "No fue posible confirmar la respuesta DGII." : safeMessage[..Math.Min(2000, safeMessage.Length)];
        SubmissionAttempts++;
        Status = ElectronicFiscalCertificationStatus.Failed;
        Revision++;
        MarkUpdated();
    }

    public void RecordImmediateResult(string? responseCode, string? status, string? responseMessage, DateTimeOffset occurredAtUtc)
    {
        if (DocumentType != "ACECF" || Status is not (ElectronicFiscalCertificationStatus.Prepared or ElectronicFiscalCertificationStatus.Failed))
            throw new DomainException("Solo se registra una respuesta inmediata para un envío ACECF pendiente.");
        if (responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera los límites permitidos.");
        var normalizedStatus = status?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedStatus) || normalizedStatus.Length > 80)
            throw new DomainException("DGII no devolvió un estado válido para la aprobación comercial.");

        ResponseCode = NormalizeOptional(responseCode);
        ResponseMessage = NormalizeOptional(responseMessage);
        SubmittedAtUtc = occurredAtUtc.ToUniversalTime();
        LastCheckedAtUtc = SubmittedAtUtc;
        SubmissionAttempts++;
        Status = normalizedStatus.ToLowerInvariant() switch
        {
            "1" or "aprobada" or "aceptada" or "aprobación comercial aprobada" => ElectronicFiscalCertificationStatus.Accepted,
            "2" or "rechazada" or "rechazado" or "aprobación comercial rechazada" => ElectronicFiscalCertificationStatus.Rejected,
            _ => ElectronicFiscalCertificationStatus.Failed
        };
        Revision++;
        MarkUpdated();
    }

    public void RecordStatus(string? returnedTrackId, string? responseCode, string? status, string? responseMessage,
        DateTimeOffset checkedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(TrackId) || Status is not (ElectronicFiscalCertificationStatus.Submitted or ElectronicFiscalCertificationStatus.Processing))
            throw new DomainException("Solo se consulta un escenario DGII con TrackId pendiente.");
        ApplyOfficialStatus(returnedTrackId, responseCode, status, responseMessage, checkedAtUtc);
    }

    public void RecordRecoveredStatus(string trackId, string? returnedTrackId, string? responseCode, string? status,
        string? responseMessage, DateTimeOffset checkedAtUtc)
    {
        if (Status is not (ElectronicFiscalCertificationStatus.Failed or ElectronicFiscalCertificationStatus.Prepared) || !string.IsNullOrWhiteSpace(TrackId))
            throw new DomainException("Solo se puede recuperar un escenario fallido o interrumpido que todavía no tiene TrackId.");
        var recoveredTrackId = trackId?.Trim();
        if (string.IsNullOrWhiteSpace(recoveredTrackId) || recoveredTrackId.Length > 120)
            throw new DomainException("El TrackId recuperado no es válido.");
        if (!string.IsNullOrWhiteSpace(returnedTrackId) && !string.Equals(recoveredTrackId, returnedTrackId.Trim(), StringComparison.Ordinal))
            throw new DomainException("La respuesta DGII corresponde a otro TrackId.");
        if (responseCode?.Length > 80 || responseMessage?.Length > 2000)
            throw new DomainException("La respuesta DGII supera los límites permitidos.");
        TrackId = recoveredTrackId;
        Status = ElectronicFiscalCertificationStatus.Submitted;
        ApplyOfficialStatus(returnedTrackId, responseCode, status, responseMessage, checkedAtUtc);
    }

    private void ApplyOfficialStatus(string? returnedTrackId, string? responseCode, string? status, string? responseMessage,
        DateTimeOffset checkedAtUtc)
    {
        if (!string.IsNullOrWhiteSpace(returnedTrackId) && !string.Equals(TrackId, returnedTrackId.Trim(), StringComparison.Ordinal))
            throw new DomainException("La respuesta DGII corresponde a otro TrackId.");
        if (responseCode?.Length > 80 || responseMessage?.Length > 2000) throw new DomainException("La respuesta DGII supera los límites permitidos.");
        Status = status?.Trim().ToLowerInvariant() switch
        {
            "aceptado" or "accepted" => ElectronicFiscalCertificationStatus.Accepted,
            "aceptado condicional" or "accepted conditional" or "acceptedconditional" or
                "aceptado con observaciones" or "acceptedwithobservations" => ElectronicFiscalCertificationStatus.AcceptedWithObservations,
            "rechazado" or "rejected" => ElectronicFiscalCertificationStatus.Rejected,
            "procesando" or "processing" or "pendiente" or "pending" => ElectronicFiscalCertificationStatus.Processing,
            _ => ElectronicFiscalCertificationStatus.Processing
        };
        ResponseCode = NormalizeOptional(responseCode);
        ResponseMessage = NormalizeOptional(responseMessage);
        LastCheckedAtUtc = checkedAtUtc.ToUniversalTime();
        Revision++;
        MarkUpdated();
    }

    private static string NormalizeScenarioName(string name)
    {
        var normalized = Path.GetFileName(name?.Trim());
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 200 || normalized.Contains('/') || normalized.Contains('\\'))
            throw new DomainException("El nombre del escenario debe ser válido y no superar 200 caracteres.");
        return normalized;
    }

    private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
