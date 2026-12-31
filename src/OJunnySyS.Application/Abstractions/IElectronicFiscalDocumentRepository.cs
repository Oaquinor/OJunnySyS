using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IElectronicFiscalDocumentRepository
{
    Task<ElectronicFiscalDocument> PrepareFromSaleAsync(Guid saleId, string documentType, string incomeType, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> PrepareFromReturnAsync(Guid returnId, string reason, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument?> GetBySaleAsync(Guid saleId, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument?> GetByReturnAsync(Guid returnId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ElectronicFiscalDocument>> GetByReturnsAsync(IReadOnlyCollection<Guid> returnIds,
        CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> RecordSignatureAsync(Guid id, string signedEcfXml, string? signedSubmissionXml,
        CancellationToken cancellationToken = default);
    Task<bool> TryBeginSubmissionAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> RecordTrackSubmissionAsync(Guid id, string environment, string? trackId,
        string? responseCode, string? responseMessage, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> RecordSummarySubmissionAsync(Guid id, string environment, string? returnedENcf,
        string? responseCode, string? responseStatus, string? responseMessage, bool? sequenceUsed,
        CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> RecordUnknownSubmissionAsync(Guid id, string environment, string message,
        CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> RecordStatusAsync(Guid id, ElectronicFiscalDocumentStatus status,
        string? responseCode, string? responseMessage, CancellationToken cancellationToken = default);
    Task<ElectronicFiscalDocument> RecordRecoveredTrackAsync(Guid id, string trackId,
        ElectronicFiscalDocumentStatus status, string? responseCode, string? responseMessage, bool? sequenceUsed,
        CancellationToken cancellationToken = default);
}

public interface IDgiiConsumerInvoiceXmlBuilder
{
    string Build(DgiiConsumerInvoiceDraft draft);
    DgiiConsumerInvoiceSummary BuildSummary(string signedEcfXml);
}

public interface IDgiiElectronicCreditNoteXmlBuilder
{
    string Build(DgiiElectronicCreditNoteDraft draft);
}

public interface IDgiiElectronicFiscalAcknowledgementBuilder
{
    string Build(DgiiElectronicFiscalAcknowledgementDraft draft);
}

public interface IDgiiIncomingFiscalDocumentParser
{
    DgiiIncomingFiscalDocument Parse(string signedXml);
}

public interface IDgiiIncomingFiscalSignatureVerifier
{
    void Verify(string signedXml, string expectedSignerRnc);
}

public interface IDgiiIncomingFiscalDocumentRepository
{
    Task<DgiiIncomingTenant?> FindTenantAsync(string taxIdentifier, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReceivedElectronicFiscalDocument>> GetRecentAsync(int limit, CancellationToken cancellationToken = default);
    Task<ReceivedElectronicFiscalDocument?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Guid?> FindIssuedDocumentIdAsync(Guid tenantId, string documentType, string electronicNcf,
        string issuerRnc, string buyerRnc, CancellationToken cancellationToken = default);
    Task<DgiiStoredIncomingFiscalDocument> SaveAsync(Guid tenantId, DgiiIncomingFiscalDocument document,
        Guid? relatedIssuedDocumentId, string xmlSha256, string signedXml, string? signedAcknowledgementXml,
        CancellationToken cancellationToken = default);
}

public interface IDgiiElectronicFiscalRepresentationBuilder
{
    ElectronicFiscalRepresentationDto Build(string signedXml, string documentType, bool isConsumerSummary, string environment);
}
