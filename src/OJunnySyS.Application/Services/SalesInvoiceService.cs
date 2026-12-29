using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class SalesInvoiceService(ISalesInvoiceRepository repository, IBusinessClock clock)
{
    public Task<SalesInvoiceDraftDto> CancelDraftAsync(Guid id, long expectedRevision, Guid actorId, CancellationToken ct = default) =>
        repository.CancelDraftAsync(id, expectedRevision, actorId, ct);
    public Task<PagedResult<SalesInvoiceDraftDto>> GetDraftsAsync(int page, Guid actorId, CancellationToken ct = default, OJunnySyS.Domain.Sales.SalesInvoiceDraftStatus status = OJunnySyS.Domain.Sales.SalesInvoiceDraftStatus.Draft)
    {
        if (!Enum.IsDefined(status)) throw new DomainException("El estado del borrador no es válido.");
        return repository.GetDraftsAsync(Math.Max(1, page), 25, actorId, ct, status);
    }
    public Task<SalesInvoiceDraftDto?> GetDraftAsync(Guid id, Guid actorId, CancellationToken ct = default) => repository.GetDraftAsync(id, actorId, ct);
    public Task<SalesInvoiceDraftDto> SaveDraftAsync(Guid? id, SaveSalesInvoiceDraftRequest request, Guid actorId, CancellationToken ct = default)
    {
        Validate(request.Invoice, actorId, false);
        return repository.SaveDraftAsync(id, request, actorId, ct);
    }

    public Task<SalesInvoicePreview> PrepareAsync(PrepareSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default)
    {
        Validate(request, actorId, true);
        return repository.PrepareAsync(request, actorId, ct);
    }

    public async Task<SaleDto> IssueAsync(IssueSalesInvoiceRequest request, Guid actorId, CancellationToken ct = default)
    {
        Validate(request.Invoice, actorId, false);
        SalesInvoiceCollectionRules.Validate(request.InitialReceipt, request.InitialReceipts, request.Invoice.RegisterCode);
        if ((request.DraftId is null) != (request.ExpectedDraftRevision is null) || request.DraftId == Guid.Empty)
            throw new DomainException("Selecciona un borrador y su versión para emitirlo.");
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.ExpectedPricingVersion))
            throw new DomainException("Revisa los importes antes de emitir la factura.");
        return SaleDtoMapper.ToDto(await repository.IssueAsync(request, actorId, ct));
    }

    private void Validate(PrepareSalesInvoiceRequest request, Guid actorId, bool checkDueDate)
    {
        if (request is null) throw new DomainException("Faltan los datos de la factura.");
        if (actorId == Guid.Empty || request.CustomerId == Guid.Empty) throw new DomainException("Selecciona un cliente para facturar.");
        if (checkDueDate && request.DueDate < DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime))
            throw new DomainException("El vencimiento no puede ser anterior a hoy.");
        if (request.Lines is null || request.Lines.Count is < 1 or > 200 ||
            request.Lines.Any(line => line.ProductId == Guid.Empty || line.Quantity <= 0 || line.DiscountPercent is < 0m or > 100m))
            throw new DomainException("La factura debe tener entre 1 y 200 líneas válidas y descuentos entre 0 y 100 por ciento.");
        SalesInvoiceManualPriceRules.Validate(request);
    }
}
