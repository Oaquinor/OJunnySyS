using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Services;

public sealed class SupplierCreditNoteService(ISupplierCreditNoteRepository repository, IBusinessClock clock)
{
    public async Task<PagedResult<SupplierCreditNoteDto>> GetPageAsync(string? search, int page, int pageSize = 25, CancellationToken ct = default)
    {
        var result = await repository.GetPageAsync(search, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
        return new PagedResult<SupplierCreditNoteDto>(result.Items.Select(Map).ToArray(), result.Page, result.PageSize, result.TotalCount);
    }

    public Task<IReadOnlyList<SupplierInvoiceReturnableLineDto>> GetReturnableLinesAsync(Guid invoiceId, CancellationToken ct = default) =>
        repository.GetReturnableLinesAsync(invoiceId, ct);

    public Task<IReadOnlyList<SupplierCreditBalanceDto>> GetAvailableCreditsAsync(string? search, CancellationToken ct = default) =>
        repository.GetAvailableCreditsAsync(search, ct);

    public Task<IReadOnlyList<SupplierCreditInvoiceOptionDto>> GetOpenInvoicesForSupplierAsync(Guid supplierId, CancellationToken ct = default) =>
        repository.GetOpenInvoicesForSupplierAsync(supplierId, ct);

    public Task<IReadOnlyList<SupplierCreditApplicationHistoryDto>> GetRecentApplicationsAsync(int limit = 50, CancellationToken ct = default) =>
        repository.GetRecentApplicationsAsync(Math.Clamp(limit, 1, 100), ct);

    public async Task<SupplierCreditNoteDto> RegisterAsync(CreateSupplierCreditNoteRequest request, Guid actorId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        return Map(await repository.RegisterAsync(request, actorId, today, ct));
    }

    public async Task<SupplierCreditApplicationDto> ApplyCreditAsync(CreateSupplierCreditApplicationRequest request, Guid actorId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        var application = await repository.ApplyCreditAsync(request, actorId, today, ct);
        return new SupplierCreditApplicationDto(application.Id, application.SupplierCreditNoteId, application.SupplierInvoiceId,
            application.SupplierId, application.Amount, application.AppliedOn, application.ActorUserId, application.CreatedAtUtc);
    }

    private static SupplierCreditNoteDto Map(SupplierCreditNote note) => new(note.Id, note.SupplierInvoiceId, note.PurchaseOrderId,
        note.PurchaseOrderNumber, note.SupplierId, note.SupplierName, note.InvoiceNumber, note.CreditNoteNumber, note.IssuedOn,
        note.Reference, note.Subtotal, note.TaxAmount, note.Total, note.AppliedToInvoiceAmount, note.UnappliedAmount,
        note.ActorUserId, note.CreatedAtUtc,
        note.Lines.OrderBy(x => x.CreatedAtUtc).Select(x => new SupplierCreditNoteLineDto(x.SupplierInvoiceLineId, x.ProductId,
            x.Sku, x.ProductName, x.Quantity, x.UnitCost, x.LineTotal, x.TaxRate, x.TaxAmount)).ToArray());
}
