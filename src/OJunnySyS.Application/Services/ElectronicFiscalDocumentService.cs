using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Services;

public sealed class ElectronicFiscalDocumentService(IElectronicFiscalDocumentRepository repository,
    ElectronicFiscalProfileService profileService, IDgiiConsumerInvoiceXmlBuilder invoiceBuilder,
    IDgiiElectronicFiscalRepresentationBuilder representationBuilder)
{
    public async Task<ElectronicFiscalDocumentDto?> GetBySaleAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        var document = await repository.GetBySaleAsync(saleId, cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<ElectronicFiscalDocumentDto?> GetByReturnAsync(Guid returnId, CancellationToken cancellationToken = default)
    {
        var document = await repository.GetByReturnAsync(returnId, cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<IReadOnlyList<ElectronicFiscalDocumentDto>> GetByReturnsAsync(IReadOnlyCollection<Guid> returnIds,
        CancellationToken cancellationToken = default)
    {
        var documents = await repository.GetByReturnsAsync(returnIds, cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<ElectronicFiscalDocumentDto> IssueConsumerInvoiceAsync(Guid saleId,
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

        if (document.Status != ElectronicFiscalDocumentStatus.Signed)
            return Map(document);
        var profile = await profileService.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura el certificado digital DGII antes de emitir.");
        if (!await repository.TryBeginSubmissionAsync(document.Id, cancellationToken))
            return Map(await repository.GetAsync(document.Id, cancellationToken));

        var environment = profile.Environment.ToString().ToLowerInvariant();
        try
        {
            var result = await profileService.SubmitDocumentAsync(document.IsConsumerSummary ? document.SubmissionXml! : document.SignedXml!,
                document.IsConsumerSummary, cancellationToken);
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

    public async Task<ElectronicFiscalDocumentDto> IssueCreditNoteAsync(Guid returnId,
        PrepareElectronicFiscalReturnRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var document = await repository.PrepareFromReturnAsync(returnId, request.Reason, cancellationToken);
        if (document.Status == ElectronicFiscalDocumentStatus.Prepared)
        {
            var signedXml = await profileService.ValidateAndSignXmlAsync("34", document.UnsignedXml, cancellationToken);
            document = await repository.RecordSignatureAsync(document.Id, signedXml, null, cancellationToken);
        }
        if (document.Status != ElectronicFiscalDocumentStatus.Signed) return Map(document);
        var profile = await profileService.GetAsync(cancellationToken)
            ?? throw new DomainException("Configura el certificado digital DGII antes de emitir.");
        if (!await repository.TryBeginSubmissionAsync(document.Id, cancellationToken))
            return Map(await repository.GetAsync(document.Id, cancellationToken));
        var environment = profile.Environment.ToString().ToLowerInvariant();
        try
        {
            var result = await profileService.SubmitDocumentAsync(document.SignedXml!, false, cancellationToken);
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
        var status = ParseStatus(result.Status)
            ?? throw new DomainException("DGII devolvió un estado no reconocido; conserva el TrackId e inténtalo más tarde.");
        return Map(await repository.RecordStatusAsync(document.Id, status, result.ResponseCode, result.Message, cancellationToken));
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
            ? representationBuilder.Build(document.SignedXml, document.DocumentType, document.IsConsumerSummary)
            : null;
        return new(document.Id, document.SaleId,
        document.DocumentType, document.ENcf, document.IssuedAtUtc, document.IsConsumerSummary, document.Status,
        document.Environment, document.TrackId, document.ResponseCode, document.ResponseMessage, document.SequenceUsed,
        document.SubmissionAttempts, document.SubmittedAtUtc, document.SaleReturnId, representation);
    }
}
