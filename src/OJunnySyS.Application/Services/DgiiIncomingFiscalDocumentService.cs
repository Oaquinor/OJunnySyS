using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Services;

public sealed class DgiiIncomingFiscalDocumentService(IDgiiIncomingFiscalDocumentRepository repository)
{
    public async Task<IReadOnlyList<ReceivedElectronicFiscalDocumentDto>> GetRecentAsync(int limit = 100,
        CancellationToken cancellationToken = default) =>
        (await repository.GetRecentAsync(Math.Clamp(limit, 1, 200), cancellationToken))
        .Select(Map).ToArray();

    public async Task<ReceivedElectronicFiscalDocumentDto?> GetAsync(Guid id,
        CancellationToken cancellationToken = default) =>
        await repository.GetAsync(id, cancellationToken) is { } document ? Map(document) : null;

    public Task<ReceivedElectronicFiscalDocument?> GetDocumentAsync(Guid id,
        CancellationToken cancellationToken = default) => repository.GetAsync(id, cancellationToken);

    private static ReceivedElectronicFiscalDocumentDto Map(ReceivedElectronicFiscalDocument document) =>
        new(document.Id, document.DocumentType, document.IssuerRnc, document.BuyerRnc, document.ElectronicNcf,
            document.CommercialState, document.RelatedIssuedDocumentId, document.ReceivedAtUtc, document.XmlSha256);
}
