using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Services;

public sealed class SupplierInvoiceService(ISupplierInvoiceRepository repository, IBusinessClock clock)
{
    public async Task<PagedResult<SupplierInvoiceDto>> GetPageAsync(string? search, int page, int pageSize = 25, CancellationToken ct = default)
    {
        var result = await repository.GetPageAsync(search, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
        return new PagedResult<SupplierInvoiceDto>(result.Items.Select(Map).ToArray(), result.Page, result.PageSize, result.TotalCount);
    }

    public Task<IReadOnlyList<PurchaseOrderInvoiceableLineDto>> GetInvoiceableLinesAsync(Guid purchaseOrderId, CancellationToken ct = default) =>
        repository.GetInvoiceableLinesAsync(purchaseOrderId, ct);

    public async Task<SupplierInvoiceDto> RegisterAsync(CreateSupplierInvoiceRequest request, Guid actorId, CancellationToken ct = default) =>
        Map(await repository.RegisterAsync(request, actorId, DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime), ct));

    public async Task<SupplierInvoiceAttachmentDto> AddAttachmentAsync(Guid invoiceId, CreateSupplierInvoiceAttachmentRequest request,
        Guid actorId, CancellationToken ct = default) => Map(await repository.AddAttachmentAsync(invoiceId, request, actorId, ct));

    public Task<SupplierInvoiceAttachmentFileDto> GetAttachmentAsync(Guid invoiceId, Guid attachmentId,
        CancellationToken ct = default) => repository.GetAttachmentAsync(invoiceId, attachmentId, ct);

    private static SupplierInvoiceDto Map(SupplierInvoice invoice) => new(invoice.Id, invoice.PurchaseOrderId,
        invoice.PurchaseOrderNumber, invoice.SupplierId, invoice.SupplierName, invoice.InvoiceNumber, invoice.IssuedOn,
        invoice.DueDate, invoice.Reference, invoice.Subtotal, invoice.TaxAmount, invoice.Total, invoice.MatchedByUserId,
        invoice.CreatedAtUtc, invoice.Lines.OrderBy(x => x.CreatedAtUtc).Select(x => new SupplierInvoiceLineDto(x.Id,
            x.PurchaseOrderLineId, x.ProductId, x.Sku, x.ProductName, x.Quantity, x.UnitCost, x.LineTotal, x.TaxRate, x.TaxAmount)).ToArray(),
        invoice.Attachments.OrderBy(x => x.CreatedAtUtc).Select(x => Map(x)).ToArray());

    private static SupplierInvoiceAttachmentDto Map(SupplierInvoiceAttachment attachment) =>
        new(attachment.Id, attachment.FileName, attachment.ContentType, attachment.SizeBytes, attachment.Sha256,
            attachment.UploadedByUserId, attachment.CreatedAtUtc);
}
