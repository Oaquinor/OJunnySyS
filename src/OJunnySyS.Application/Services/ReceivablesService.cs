using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

public sealed class ReceivablesService(IReceivablesRepository repository, IBusinessClock clock)
{
    public Task<IReadOnlyList<ReceiptHistoryItem>> HistoryAsync(Guid actor, CancellationToken ct = default) =>
        repository.HistoryAsync(actor, ct);

    public Task<string> ReverseCashAsync(Guid receiptId, Guid actor, string reason, CancellationToken ct = default) =>
        repository.ReverseCashAsync(receiptId, actor, reason, ct);

    public Task<ReceivablesAgingReport> GetAgingAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default) =>
        GetAgingPageAsync(asOfDate, page: 1, pageSize: 100, cancellationToken);

    public async Task<ReceivablesAgingReport> GetAgingPageAsync(DateOnly? asOfDate, int page, int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var asOf = asOfDate ?? DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        var size = Math.Clamp(pageSize, 1, 100);
        var pageData = await repository.GetOpenReceivablesPageAsync(asOf, page, size, cancellationToken);
        var summary = pageData.Summary;
        return new ReceivablesAgingReport(asOf, summary.OpenInvoices, summary.TotalBalance, summary.Bands,
            pageData.Items, pageData.Page, pageData.PageSize);
    }
}
