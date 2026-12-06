using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Services;

public sealed class ElectronicFiscalCertificationService(IElectronicFiscalCertificationRepository repository,
    ElectronicFiscalProfileService profileService, ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<ElectronicFiscalCertificationAttemptDto>> GetRecentAsync(CancellationToken cancellationToken = default) =>
        (await repository.GetRecentAsync(100, cancellationToken)).Select(Map).ToArray();

    public async Task<ElectronicFiscalLocalValidationDto> ValidateScenarioLocallyAsync(string documentType,
        string unsignedXml, CancellationToken cancellationToken = default)
    {
        var signature = await profileService.ValidateXmlLocallyAsync(documentType, unsignedXml, cancellationToken);
        return new(documentType, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(unsignedXml))),
            signature.CertificateThumbprint, signature.CertificateExpiresAtUtc,
            Encoding.UTF8.GetByteCount(signature.SignedXml));
    }

    public async Task<ElectronicFiscalCertificationAttemptDto> SubmitScenarioAsync(string scenarioName, string documentType,
        string unsignedXml, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(unsignedXml) || unsignedXml.Length > 2_000_000)
            throw new DomainException("El XML del escenario está vacío o supera el máximo de 2 MB.");
        var signedXml = await profileService.SignCertificationScenarioAsync(documentType, unsignedXml, cancellationToken);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(unsignedXml)));
        var attempt = await repository.CreateAsync(scenarioName, documentType, hash,
            tenantContext.CurrentUserId ?? throw new DomainException("No se pudo identificar al usuario responsable."), cancellationToken);
        try
        {
            var result = string.Equals(documentType, "ACECF", StringComparison.Ordinal)
                ? await profileService.SubmitSignedApprovalCommercialScenarioAsync(signedXml, cancellationToken)
                : await profileService.SubmitSignedCertificationScenarioAsync(signedXml, cancellationToken);
            if (string.Equals(documentType, "ACECF", StringComparison.Ordinal))
                return Map(await repository.RecordImmediateResultAsync(attempt.Id, result.ResponseCode, result.Status, result.Message, cancellationToken));
            return Map(await repository.RecordSubmissionAsync(attempt.Id, result.TrackId, result.ResponseCode, result.Message, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await repository.RecordTransportFailureAsync(attempt.Id,
                "La transmisión quedó sin respuesta confirmada. Consulta CerteCF antes de volver a enviar este escenario.", CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await repository.RecordTransportFailureAsync(attempt.Id,
                "No se confirmó la respuesta de DGII. Consulta CerteCF antes de volver a enviar este escenario.", CancellationToken.None);
            throw;
        }
    }

    public async Task<ElectronicFiscalCertificationAttemptDto> QueryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var attempt = await repository.GetAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(attempt.TrackId))
            throw new DomainException("Este escenario todavía no tiene un TrackId consultable.");
        if (attempt.Status is not (ElectronicFiscalCertificationStatus.Submitted or ElectronicFiscalCertificationStatus.Processing))
            throw new DomainException("El escenario ya tiene una respuesta final de DGII.");
        var result = await profileService.QueryCertificationScenarioAsync(attempt.TrackId, cancellationToken);
        return Map(await repository.RecordStatusAsync(attempt.Id, result.TrackId, result.ResponseCode, result.Status,
            result.Message, cancellationToken));
    }

    public async Task<ElectronicFiscalCertificationAttemptDto> RecoverAndQueryAsync(Guid id, string trackId,
        CancellationToken cancellationToken = default)
    {
        var attempt = await repository.GetAsync(id, cancellationToken);
        if (attempt.Status is not (ElectronicFiscalCertificationStatus.Failed or ElectronicFiscalCertificationStatus.Prepared) || !string.IsNullOrWhiteSpace(attempt.TrackId))
            throw new DomainException("Solo se recupera un envío fallido o interrumpido sin TrackId. Usa la consulta normal para los demás escenarios.");
        if (string.IsNullOrWhiteSpace(trackId) || trackId.Trim().Length > 120)
            throw new DomainException("Escribe el TrackId que muestra CerteCF para este escenario.");

        var recoveredTrackId = trackId.Trim();
        var result = await profileService.QueryCertificationScenarioAsync(recoveredTrackId, cancellationToken);
        return Map(await repository.RecordRecoveredStatusAsync(attempt.Id, recoveredTrackId, result.TrackId,
            result.ResponseCode, result.Status, result.Message, cancellationToken));
    }

    private static ElectronicFiscalCertificationAttemptDto Map(ElectronicFiscalCertificationAttempt attempt) =>
        new(attempt.Id, attempt.ScenarioName, attempt.DocumentType, attempt.XmlSha256, attempt.Status, attempt.TrackId,
            attempt.ResponseCode, attempt.ResponseMessage, attempt.SubmissionAttempts, attempt.CreatedAtUtc,
            attempt.SubmittedAtUtc, attempt.LastCheckedAtUtc);
}
