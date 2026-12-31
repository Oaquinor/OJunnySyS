using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Services;

public sealed class ElectronicFiscalDocumentService(IElectronicFiscalDocumentRepository repository,
    ElectronicFiscalProfileService profileService, TenantSettingsService tenantSettings,
    IDgiiConsumerInvoiceXmlBuilder invoiceBuilder,
    IDgiiElectronicFiscalRepresentationBuilder representationBuilder)
{
    // Before the first attempt, the persisted environment is only a default.
    // Use the current destination for the confirmation, never for a past submission.
    private async Task<ElectronicFiscalDocumentDto> ForReviewAsync(ElectronicFiscalDocument document, CancellationToken ct)
    {
        var dto = Map(document);
        if (document.Status is not (ElectronicFiscalDocumentStatus.Prepared or ElectronicFiscalDocumentStatus.Signed))
            return dto;
        var profile = await profileService.GetAsync(ct);
        return dto with { Environment = profile?.Environment.ToString().ToLowerInvariant() ?? string.Empty };
    }

    private static void EnsureConfirmation(string? expected, DgiiEnvironment current)
    {
        if (expected is not null && !string.Equals(expected, current.ToString(), StringComparison.OrdinalIgnoreCase))
            throw new DomainException("Cambió el ambiente de emisión. Actualiza el recibo y vuelve a confirmarlo. No se transmitió el documento.");
    }

    public async Task<ElectronicFiscalDocumentDto?> GetBySaleAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        var document = await repository.GetBySaleAsync(saleId, cancellationToken);
        return document is null ? null : await ForReviewAsync(document, cancellationToken);
    }

    public async Task<ElectronicFiscalDocumentDto?> GetByReturnAsync(Guid returnId, CancellationToken cancellationToken = default)
    {
        var document = await repository.GetByReturnAsync(returnId, cancellationToken);
        return document is null ? null : await ForReviewAsync(document, cancellationToken);
    }

    public async Task<IReadOnlyList<ElectronicFiscalDocumentDto>> GetByReturnsAsync(IReadOnlyCollection<Guid> returnIds,
        CancellationToken cancellationToken = default)
    {
        var documents = await repository.GetByReturnsAsync(returnIds, cancellationToken);
        var needsProfile = documents.Any(x => x.Status is ElectronicFiscalDocumentStatus.Prepared or ElectronicFiscalDocumentStatus.Signed);
        if (!needsProfile) return documents.Select(Map).ToArray();
        var profile = await profileService.GetAsync(cancellationToken);
        var destination = profile?.Environment.ToString().ToLowerInvariant() ?? string.Empty;
        return documents.Select(x => x.Status is ElectronicFiscalDocumentStatus.Prepared or ElectronicFiscalDocumentStatus.Signed
            ? Map(x) with { Environment = destination } : Map(x)).ToArray();
    }

    public async Task<ElectronicFiscalDocumentDto> PrepareConsumerInvoiceAsync(Guid saleId,
        PrepareElectronicFiscalSaleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var document = await repository.PrepareFromSaleAsync(saleId, request.DocumentType, request.IncomeType, cancellationToken);
        if (document.Status is ElectronicFiscalDocumentStatus.Prepared)
        {
            var signedEcf = await profileService.ValidateAndSignXmlAsync(document.DocumentType, document.UnsignedXml, cancellationToken);
            string? signedSubmission = null;
            if (document.IsConsumerSummary)
            {
                var summary = invoiceBuilder.BuildSummary(signedEcf);
                signedSubmission = await profileService.ValidateAndSignXmlAsync("RFCE32", summary.Xml, cancellationToken);
            }
            document = await repository.RecordSignatureAsync(document.Id, signedEcf, signedSubmission, cancellationToken);
        }

        return await ForReviewAsync(document, cancellationToken);
    }

    public async Task<ElectronicFiscalDocumentDto> SubmitPreparedSaleAsync(Guid saleId, Guid documentId,
        CancellationToken cancellationToken = default, string? expectedEnvironment = null)
    {
        var document = await repository.GetAsync(documentId, cancellationToken);
        if (document.SaleId != saleId || document.SaleReturnId is not null)
            throw new DomainException("El comprobante fiscal no pertenece a esta venta.");
        if (document.Status != ElectronicFiscalDocumentStatus.Signed)
            return Map(document);
        var profile = await profileService.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura el certificado digital DGII antes de emitir.");
        EnsureConfirmation(expectedEnvironment, profile.Environment);
        if (!await repository.TryBeginSubmissionAsync(document.Id, cancellationToken))
            return Map(await repository.GetAsync(document.Id, cancellationToken));

        var environment = profile.Environment.ToString().ToLowerInvariant();
        try
        {
            var result = await profileService.SubmitDocumentAsync(document.IsConsumerSummary ? document.SubmissionXml! : document.SignedXml!,
                document.IsConsumerSummary, cancellationToken, profile.Environment);
            document = document.IsConsumerSummary
                ? await repository.RecordSummarySubmissionAsync(document.Id, environment, result.ElectronicNcf,
                    result.ResponseCode, result.Status, result.Message, result.SequenceUsed, cancellationToken)
                : await repository.RecordTrackSubmissionAsync(document.Id, environment, result.TrackId,
                    result.ResponseCode, result.Message, cancellationToken);
            return Map(document);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await repository.RecordUnknownSubmissionAsync(document.Id, environment,
                "Se canceló la espera de respuesta DGII. El resultado podría haberse registrado; consulta el estado antes de actuar.", CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            await repository.RecordUnknownSubmissionAsync(document.Id, environment,
                $"No se confirmó la respuesta de DGII ({ex.GetType().Name}). No se reenviará automáticamente para evitar duplicar el e-NCF.", CancellationToken.None);
            throw;
        }
    }

    public async Task<ElectronicFiscalDocumentDto> PrepareCreditNoteAsync(Guid returnId,
        PrepareElectronicFiscalReturnRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var document = await repository.PrepareFromReturnAsync(returnId, request.Reason, cancellationToken);
        if (document.Status == ElectronicFiscalDocumentStatus.Prepared)
        {
            var signedXml = await profileService.ValidateAndSignXmlAsync("34", document.UnsignedXml, cancellationToken);
            document = await repository.RecordSignatureAsync(document.Id, signedXml, null, cancellationToken);
        }
        return await ForReviewAsync(document, cancellationToken);
    }

    public async Task<ElectronicFiscalDocumentDto> SubmitPreparedCreditNoteAsync(Guid returnId, Guid documentId,
        CancellationToken cancellationToken = default, string? expectedEnvironment = null)
    {
        var document = await repository.GetAsync(documentId, cancellationToken);
        if (document.SaleReturnId != returnId)
            throw new DomainException("El comprobante fiscal no pertenece a esta devolución.");
        if (document.Status != ElectronicFiscalDocumentStatus.Signed) return Map(document);
        var profile = await profileService.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura el certificado digital DGII antes de emitir.");
        EnsureConfirmation(expectedEnvironment, profile.Environment);
        if (!await repository.TryBeginSubmissionAsync(document.Id, cancellationToken))
            return Map(await repository.GetAsync(document.Id, cancellationToken));
        var environment = profile.Environment.ToString().ToLowerInvariant();
        try
        {
            var result = await profileService.SubmitDocumentAsync(document.SignedXml!, false, cancellationToken, profile.Environment);
            document = await repository.RecordTrackSubmissionAsync(document.Id, environment, result.TrackId,
                result.ResponseCode, result.Message, cancellationToken);
            return Map(document);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await repository.RecordUnknownSubmissionAsync(document.Id, environment,
                "Se canceló la espera de respuesta DGII. Consulta el estado antes de volver a transmitir la nota.", CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            await repository.RecordUnknownSubmissionAsync(document.Id, environment,
                $"No se confirmó la respuesta DGII ({ex.GetType().Name}). No se reenviará automáticamente para evitar duplicar el e-NCF.", CancellationToken.None);
            throw;
        }
    }

    public async Task<ElectronicFiscalDocumentDto> QueryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var document = await repository.GetAsync(id, cancellationToken);
        if (document.TrackId is null || document.Status is not (ElectronicFiscalDocumentStatus.Submitted or ElectronicFiscalDocumentStatus.Processing))
            throw new DomainException("Este documento no tiene un TrackId pendiente de consulta. Los RFCE reciben respuesta síncrona.");
        var result = await profileService.QueryDocumentAsync(document.TrackId, document.Environment, cancellationToken);
        if (!string.Equals(result.TrackId, document.TrackId, StringComparison.Ordinal)
            || (result.ElectronicNcf is not null && !string.Equals(result.ElectronicNcf, document.ENcf, StringComparison.OrdinalIgnoreCase))
            || (result.IssuerRnc is not null && !MatchesIssuer(document, result.IssuerRnc)))
            throw new DomainException("La respuesta no coincide con el comprobante consultado. Conservamos su estado y su TrackId sin reenviar.");
        var status = ParseStatus(result.Status)
            ?? throw new DomainException("DGII devolvió un estado no reconocido; conserva el TrackId e inténtalo más tarde.");
        return Map(await repository.RecordStatusAsync(document.Id, status, result.ResponseCode, result.Message, cancellationToken));
    }

    public async Task<ElectronicFiscalDocumentDto> ReconcileUnknownSubmissionAsync(Guid id,
        CancellationToken cancellationToken = default)
    {
        var document = await repository.GetAsync(id, cancellationToken);
        if (document.Status != ElectronicFiscalDocumentStatus.SubmissionUnknown || document.TrackId is not null || document.IsConsumerSummary)
            throw new DomainException("Solo se busca un TrackId para un e-CF estándar con envío incierto y sin respuesta. No se volverá a transmitir el documento.");
        if (string.Equals(document.Environment, "certification", StringComparison.OrdinalIgnoreCase))
            throw new DomainException("DGII no publica la consulta automática de TrackIds para CerteCF. Introduce el TrackId recibido y verifica el estado antes de continuar; el documento no se retransmitirá.");

        var issuerRnc = await GetIssuerRncAsync(cancellationToken);

        var trackReferences = await profileService.QueryDocumentTrackIdsAsync(document.Environment, issuerRnc,
            document.ENcf, cancellationToken);
        if (trackReferences.Count == 0)
            throw new DomainException("DGII no encontró TrackIds para este RNC y e-NCF. El documento permanece pendiente y no se retransmitió.");
        if (trackReferences.Count > 20)
            throw new DomainException("DGII devolvió demasiados TrackIds para asociarlos automáticamente. El documento permanece pendiente; no se retransmitió.");

        var verified = new List<(string TrackId, DgiiTrackStatusResponse Result)>();
        foreach (var reference in trackReferences)
        {
            if (string.IsNullOrWhiteSpace(reference.TrackId)) continue;
            var result = await profileService.QueryDocumentAsync(reference.TrackId, document.Environment, cancellationToken);
            var resultRnc = new string((result.IssuerRnc ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
            if (string.Equals(result.TrackId, reference.TrackId, StringComparison.Ordinal)
                && string.Equals(resultRnc, issuerRnc, StringComparison.Ordinal)
                && string.Equals(result.ElectronicNcf, document.ENcf, StringComparison.OrdinalIgnoreCase))
                verified.Add((reference.TrackId, result));
        }

        if (verified.Count == 0)
            throw new DomainException("DGII devolvió TrackIds, pero ninguno pudo verificarse contra el RNC y e-NCF de esta venta. No se vinculó ni retransmitió ninguno.");
        if (verified.Count > 1)
            throw new DomainException("DGII devolvió varios TrackIds válidos para este e-NCF. Requiere revisión antes de continuar; no se modificó ni retransmitió el documento.");

        var match = verified[0];
        var status = ParseStatus(match.Result.Status)
            ?? throw new DomainException("DGII todavía no devolvió un estado fiscal válido para el TrackId encontrado. Conserva el documento pendiente y vuelve a consultar; no se retransmitió.");
        document = await repository.RecordRecoveredTrackAsync(document.Id, match.TrackId, status,
            match.Result.ResponseCode, match.Result.Message, match.Result.SequenceUsed, cancellationToken);
        return Map(document);
    }

    public async Task<ElectronicFiscalDocumentDto> RecoverUnknownSubmissionWithTrackIdAsync(Guid id, string trackId,
        CancellationToken cancellationToken = default)
    {
        var document = await repository.GetAsync(id, cancellationToken);
        if (document.Status != ElectronicFiscalDocumentStatus.SubmissionUnknown || document.TrackId is not null || document.IsConsumerSummary)
            throw new DomainException("Solo se recupera manualmente el TrackId de un e-CF estándar con respuesta incierta. No se retransmitirá el documento.");
        if (string.IsNullOrWhiteSpace(trackId) || trackId.Trim().Length > 120)
            throw new DomainException("Escribe el TrackId recibido de DGII.");

        var issuerRnc = await GetIssuerRncAsync(cancellationToken);
        var normalizedTrackId = trackId.Trim();
        var result = await profileService.QueryDocumentAsync(normalizedTrackId, document.Environment, cancellationToken);
        var resultRnc = new string((result.IssuerRnc ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        if (!string.Equals(result.TrackId, normalizedTrackId, StringComparison.Ordinal)
            || !string.Equals(resultRnc, issuerRnc, StringComparison.Ordinal)
            || !string.Equals(result.ElectronicNcf, document.ENcf, StringComparison.OrdinalIgnoreCase))
            throw new DomainException("El TrackId consultado no coincide con el RNC emisor y el e-NCF de esta venta. El documento sigue pendiente y no se retransmitió.");

        var status = ParseStatus(result.Status)
            ?? throw new DomainException("DGII todavía no devolvió un estado fiscal válido para este TrackId. El documento sigue pendiente; no se retransmitió.");
        document = await repository.RecordRecoveredTrackAsync(document.Id, normalizedTrackId, status,
            result.ResponseCode, result.Message, result.SequenceUsed, cancellationToken);
        return Map(document);
    }

    private static bool MatchesIssuer(ElectronicFiscalDocument document, string issuer)
    {
        // Compare against the issuer at issue time, not an editable company setting.
        using var input = new StringReader(document.UnsignedXml);
        using var xml = System.Xml.XmlReader.Create(input, new System.Xml.XmlReaderSettings
        {
            DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2_000_000
        });
        if (!xml.ReadToFollowing("RNCEmisor")) return false;
        return string.Equals(xml.ReadElementContentAsString(), new string(issuer.Where(char.IsAsciiDigit).ToArray()), StringComparison.Ordinal);
    }

    private async Task<string> GetIssuerRncAsync(CancellationToken cancellationToken)
    {
        var settings = await tenantSettings.GetAsync(cancellationToken);
        var issuerRnc = new string((settings.TaxIdentifier ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        if (issuerRnc.Length != 9)
            throw new DomainException("Completa el RNC emisor de nueve dígitos en Empresa e impuestos antes de recuperar el TrackId.");
        return issuerRnc;
    }

    private static ElectronicFiscalDocumentStatus? ParseStatus(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "procesando" or "en proceso" => ElectronicFiscalDocumentStatus.Processing,
        "aceptado" => ElectronicFiscalDocumentStatus.Accepted,
        "aceptado condicional" or "aceptado con observaciones" => ElectronicFiscalDocumentStatus.AcceptedWithObservations,
        "rechazado" => ElectronicFiscalDocumentStatus.Rejected,
        _ => null
    };

    private ElectronicFiscalDocumentDto Map(ElectronicFiscalDocument document)
    {
        var representation = document.SignedXml is not null && document.Status is
            (ElectronicFiscalDocumentStatus.Accepted or ElectronicFiscalDocumentStatus.AcceptedWithObservations)
            ? representationBuilder.Build(document.SignedXml, document.DocumentType, document.IsConsumerSummary, document.Environment)
            : null;
        return new(document.Id, document.SaleId,
        document.DocumentType, document.ENcf, document.IssuedAtUtc, document.IsConsumerSummary, document.Status,
        document.Environment, document.TrackId, document.ResponseCode, document.ResponseMessage, document.SequenceUsed,
        document.SubmissionAttempts, document.SubmittedAtUtc, document.SaleReturnId, representation);
    }
}
