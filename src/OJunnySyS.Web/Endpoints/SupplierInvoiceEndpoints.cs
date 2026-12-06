using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class SupplierInvoiceEndpoints
{
    public static void MapSupplierInvoiceEndpoints(this WebApplication app)
    {
        var invoices = app.MapGroup("/api/v1/supplier-invoices").RequireAuthorization("PurchasingWrite");
        invoices.MapGet("/{invoiceId:guid}/attachments/{attachmentId:guid}", async (Guid invoiceId, Guid attachmentId,
            SupplierInvoiceService service, AuditLogService audit, HttpContext context, CancellationToken ct) =>
        {
            try
            {
                var file = await service.GetAttachmentAsync(invoiceId, attachmentId, ct);
                await audit.RecordPrivateAttachmentReadAsync(new PrivateAttachmentReadRequest(attachmentId,
                    PrivateAttachmentKind.SupplierInvoice, context.TraceIdentifier), ct);
                context.Response.Headers.CacheControl = "private, no-store";
                context.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.File(file.Content!, file.ContentType, file.FileName, enableRangeProcessing: false);
            }
            catch (DomainException) { return Results.NotFound(); }
        });
        invoices.MapPost("/{invoiceId:guid}/attachments", async (Guid invoiceId,
            CreateSupplierInvoiceAttachmentRequest request, ClaimsPrincipal user, SupplierInvoiceService service,
            CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
                    return Results.Unauthorized();
                return Results.Created($"/api/v1/supplier-invoices/{invoiceId}/attachments",
                    await service.AddAttachmentAsync(invoiceId, request, actorId, ct));
            }
            catch (DomainException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["attachment"] = [ex.Message] });
            }
        });
        invoices.MapGet("/", async (string? search, int? page, int? pageSize, SupplierInvoiceService service, CancellationToken ct) =>
            Results.Ok(await service.GetPageAsync(search, page ?? 1, pageSize ?? 25, ct)));
        invoices.MapGet("/purchase-orders/{purchaseOrderId:guid}/invoiceable-lines", async (Guid purchaseOrderId,
            SupplierInvoiceService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.GetInvoiceableLinesAsync(purchaseOrderId, ct)); }
            catch (DomainException ex) { return Results.NotFound(new { error = ex.Message }); }
        });
        invoices.MapPost("/", async (CreateSupplierInvoiceRequest request, ClaimsPrincipal user,
            SupplierInvoiceService service, CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
                    return Results.Unauthorized();
                var invoice = await service.RegisterAsync(request, actorId, ct);
                return Results.Created($"/api/v1/supplier-invoices/{invoice.Id}", invoice);
            }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplierInvoice"] = [ex.Message] }); }
        });
    }
}
