using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class SupplierCreditNoteEndpoints
{
    public static void MapSupplierCreditNoteEndpoints(this WebApplication app)
    {
        var notes = app.MapGroup("/api/v1/supplier-credit-notes").RequireAuthorization("PurchasingWrite");
        notes.MapGet("/", async (string? search, int? page, int? pageSize, SupplierCreditNoteService service, CancellationToken ct) =>
            Results.Ok(await service.GetPageAsync(search, page ?? 1, pageSize ?? 25, ct)));
        notes.MapGet("/invoices/{supplierInvoiceId:guid}/returnable-lines", async (Guid supplierInvoiceId,
            SupplierCreditNoteService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.GetReturnableLinesAsync(supplierInvoiceId, ct)); }
            catch (DomainException ex) { return Results.NotFound(new { error = ex.Message }); }
        });
        notes.MapPost("/", async (CreateSupplierCreditNoteRequest request, ClaimsPrincipal user,
            SupplierCreditNoteService service, CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Results.Unauthorized();
                var note = await service.RegisterAsync(request, actorId, ct);
                return Results.Created($"/api/v1/supplier-credit-notes/{note.Id}", note);
            }
            catch (DomainException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplierCreditNote"] = [ex.Message] });
            }
        });
    }
}
