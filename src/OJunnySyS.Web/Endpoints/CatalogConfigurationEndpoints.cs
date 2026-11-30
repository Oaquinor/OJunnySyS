using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class CatalogConfigurationEndpoints
{
    public static void MapCatalogConfigurationEndpoints(this WebApplication app)
    {
        var priceLists = app.MapGroup("/api/v1/price-lists").RequireAuthorization("CatalogWrite");
        priceLists.MapGet("/", async (bool? includeInactive, PriceListService service, CancellationToken ct) => Results.Ok(await service.GetAsync(includeInactive ?? false, ct)));
        priceLists.MapGet("/{id:guid}/products", async (Guid id, string? search, int? page, int? pageSize, PriceListService service, CancellationToken ct) =>
            Results.Ok(await service.GetProductsAsync(id, search, Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? 25, 1, 100), ct)));
        priceLists.MapPost("/", async (CreatePriceListRequest request, PriceListService service, CancellationToken ct) =>
        {
            try { var list = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/price-lists/{list.Id}", list); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["priceList"] = [ex.Message] }); }
        });
        priceLists.MapPut("/{id:guid}", async (Guid id, UpdatePriceListRequest request, PriceListService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["priceList"] = [ex.Message] }); }
        });
        priceLists.MapPatch("/{id:guid}/activation", async (Guid id, SetPriceListActiveRequest request, PriceListService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.SetActiveAsync(id, request, ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["priceList"] = [ex.Message] }); }
        });
        priceLists.MapPut("/{id:guid}/products/{productId:guid}", async (Guid id, Guid productId, SetProductPriceRequest request, PriceListService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.SetProductPriceAsync(id, productId, request, ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["price"] = [ex.Message] }); }
        });
        priceLists.MapDelete("/{id:guid}/products/{productId:guid}", async (Guid id, Guid productId, long expectedRevision, PriceListService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.RemoveProductPriceAsync(id, productId, new RemoveProductPriceRequest(expectedRevision), ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["price"] = [ex.Message] }); }
        });
        var paymentMethods = app.MapGroup("/api/v1/pos/payment-methods").RequireAuthorization("PaymentMethodsManage");
paymentMethods.MapGet("/", async (bool? includeInactive, PosPaymentMethodService service, CancellationToken ct) => Results.Ok(await service.GetAsync(includeInactive ?? false, ct)));
paymentMethods.MapPost("/", async (CreatePaymentMethodRequest request, PosPaymentMethodService service, CancellationToken ct) =>
{
    try { var method = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/pos/payment-methods/{method.Id}", method); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["paymentMethod"] = [ex.Message] }); }
});
paymentMethods.MapPut("/{id:guid}", async (Guid id, UpdatePaymentMethodRequest request, PosPaymentMethodService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["paymentMethod"] = [ex.Message] }); }
});
paymentMethods.MapPatch("/{id:guid}/activation", async (Guid id, SetPaymentMethodActiveRequest request, PosPaymentMethodService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.SetActiveAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["paymentMethod"] = [ex.Message] }); }
});
var taxProfiles = app.MapGroup("/api/v1/tax-profiles").RequireAuthorization("CatalogWrite");
taxProfiles.MapGet("/", async (bool? includeInactive, TaxProfileService service, CancellationToken ct) => Results.Ok(await service.GetAsync(includeInactive ?? false, ct)));
taxProfiles.MapPost("/", async (CreateTaxProfileRequest request, TaxProfileService service, CancellationToken ct) =>
{
    try { var profile = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/tax-profiles/{profile.Id}", profile); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["taxProfile"] = [ex.Message] }); }
}).RequireAuthorization();
taxProfiles.MapPut("/{id:guid}", async (Guid id, UpdateTaxProfileRequest request, TaxProfileService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["taxProfile"] = [ex.Message] }); }
});
taxProfiles.MapPatch("/{id:guid}/activation", async (Guid id, SetTaxProfileActiveRequest request, TaxProfileService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.SetActiveAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["taxProfile"] = [ex.Message] }); }
});

    }
}
