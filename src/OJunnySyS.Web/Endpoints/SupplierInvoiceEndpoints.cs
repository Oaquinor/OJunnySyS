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
