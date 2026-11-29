using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Web.Endpoints;

public static class PosSalesEndpoints
{
    public static void MapPosSalesEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();var salesQuotes = api.MapGroup("/sales/quotes").RequireAuthorization("SalesQuoteManage");
salesQuotes.MapGet("/", async (SalesQuoteService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)));
salesQuotes.MapGet("/catalog", async (string? search, SalesQuoteStatus? status, int? page, int? pageSize, SalesQuoteService service, CancellationToken ct) =>
    Results.Ok(await service.GetPageAsync(search, status, page ?? 1, pageSize ?? 25, ct)));
salesQuotes.MapGet("/{id:guid}", async (Guid id, SalesQuoteService service, CancellationToken ct) =>
    await service.GetByIdAsync(id, ct) is { } quote ? Results.Ok(quote) : Results.NotFound());
salesQuotes.MapPost("/", async (CreateSalesQuoteRequest request, SalesQuoteService service, CancellationToken ct) =>
{
    try { var quote = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/sales/quotes/{quote.Id}", quote); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["quote"] = [ex.Message] }); }
});
salesQuotes.MapPut("/{id:guid}", async (Guid id, UpdateSalesQuoteRequest request, SalesQuoteService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["quote"] = [ex.Message] }); }
});
salesQuotes.MapPost("/{id:guid}/send", async (Guid id, SalesQuoteStatusRequest request, SalesQuoteService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.MarkSentAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["quote"] = [ex.Message] }); }
});
salesQuotes.MapPost("/{id:guid}/accept", async (Guid id, SalesQuoteStatusRequest request, SalesQuoteService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.AcceptAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["quote"] = [ex.Message] }); }
});
salesQuotes.MapPost("/{id:guid}/reject", async (Guid id, SalesQuoteStatusRequest request, SalesQuoteService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.RejectAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["quote"] = [ex.Message] }); }
});
salesQuotes.MapPost("/{id:guid}/cancel", async (Guid id, SalesQuoteStatusRequest request, SalesQuoteService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.CancelAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["quote"] = [ex.Message] }); }
});
salesQuotes.MapPost("/{id:guid}/convert", async (Guid id, ConvertSalesQuoteRequest request, ClaimsPrincipal user, SalesQuoteService service, CancellationToken ct) =>
{
    try { var sale = await service.ConvertAsync(id, CurrentActorId(user), request, ct); return Results.Created($"/api/v1/sales/{sale.Id}", sale); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["quote"] = [ex.Message] }); }
}).RequireAuthorization("Checkout");
var parkedSales = api.MapGroup("/pos/parked-sales").RequireAuthorization("Checkout");
parkedSales.MapGet("/", async (string? registerCode, ParkedSaleService service, CancellationToken ct) =>
    Results.Ok(await service.GetParkedSalesAsync(registerCode ?? "MAIN", ct)));
parkedSales.MapPost("/", async (ParkSaleRequest request, ClaimsPrincipal user, ParkedSaleService service, CancellationToken ct) =>
{
    try { var parked = await service.ParkSaleAsync(request, CurrentActorId(user), ct); return Results.Created($"/api/v1/pos/parked-sales/{parked.Id}", parked); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["parkedSale"] = [ex.Message] }); }
});
parkedSales.MapPost("/{id:guid}/cancel", async (Guid id, CancelParkedSaleRequest request, ClaimsPrincipal user, ParkedSaleService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.CancelParkedSaleAsync(id, CurrentActorId(user), request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["parkedSale"] = [ex.Message] }); }
});
    }

    private static Guid CurrentActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}
