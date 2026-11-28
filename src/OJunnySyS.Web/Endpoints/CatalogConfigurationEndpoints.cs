using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class CatalogConfigurationEndpoints
{
    public static void MapCatalogConfigurationEndpoints(this WebApplication app)
    {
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
