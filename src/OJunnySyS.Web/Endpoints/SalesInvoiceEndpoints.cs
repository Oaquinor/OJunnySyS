using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class SalesInvoiceEndpoints
{
    public static void MapSalesInvoiceEndpoints(this WebApplication app)
    {
        var invoices = app.MapGroup("/api/v1/sales/invoices").RequireAuthorization("SalesInvoiceManage");
        invoices.MapGet("/drafts", async (int? page, OJunnySyS.Domain.Sales.SalesInvoiceDraftStatus? status, ClaimsPrincipal user, SalesInvoiceService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.GetDraftsAsync(page ?? 1, Actor(user), ct, status ?? OJunnySyS.Domain.Sales.SalesInvoiceDraftStatus.Draft)); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["status"] = [ex.Message] }); }
        });
        invoices.MapGet("/drafts/{id:guid}", async (Guid id, ClaimsPrincipal user, SalesInvoiceService service, CancellationToken ct) =>
            await service.GetDraftAsync(id, Actor(user), ct) is { } draft ? Results.Ok(draft) : Results.NotFound());
        invoices.MapPost("/drafts", async (SaveSalesInvoiceDraftRequest request, ClaimsPrincipal user, SalesInvoiceService service, CancellationToken ct) =>
        {
            try { var draft = await service.SaveDraftAsync(null, request, Actor(user), ct); return Results.Created($"/api/v1/sales/invoices/drafts/{draft.Id}", draft); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["draft"] = [ex.Message] }); }
        });
        invoices.MapPut("/drafts/{id:guid}", async (Guid id, SaveSalesInvoiceDraftRequest request, ClaimsPrincipal user, SalesInvoiceService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.SaveDraftAsync(id, request, Actor(user), ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["draft"] = [ex.Message] }); }
        });
        invoices.MapPost("/drafts/{id:guid}/cancel", async (Guid id, CancelSalesInvoiceDraftRequest request, ClaimsPrincipal user, SalesInvoiceService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.CancelDraftAsync(id, request.ExpectedRevision, Actor(user), ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["draft"] = [ex.Message] }); }
        });
        invoices.MapPost("/preview", async (PrepareSalesInvoiceRequest request, ClaimsPrincipal user, SalesInvoiceService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.PrepareAsync(request, Actor(user), ct)); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["invoice"] = [ex.Message] }); }
        });
        invoices.MapPost("/", async (IssueSalesInvoiceRequest request, ClaimsPrincipal user, SalesInvoiceService service, CancellationToken ct) =>
        {
            try { var sale = await service.IssueAsync(request, Actor(user), ct); return Results.Ok(sale); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["invoice"] = [ex.Message] }); }
        });
    }

    private static Guid Actor(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}
