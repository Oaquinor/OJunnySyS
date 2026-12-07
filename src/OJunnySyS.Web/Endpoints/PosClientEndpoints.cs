using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Web.Identity;
using OJunnySyS.Web.Navigation;

namespace OJunnySyS.Web.Endpoints;

public static class PosClientEndpoints
{
    public static void MapPosClientEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();
        var posClientApi = api.MapGroup("/pos/client").RequireAuthorization("Checkout");
        posClientApi.MapGet("/navigation", (ClaimsPrincipal user) => Results.Ok(
            ModuleNavigationCatalog.GetVisibleModules(user).Select(entry => new TenantNavigationModuleDto(
                entry.Module.Key,
                entry.Module.Label,
                entry.Module.Description,
                entry.Module.Icon,
                entry.EntryPath,
                entry.Module.GetVisibleItems(user).Select(item => new TenantNavigationItemDto(item.Href, item.Label, item.Icon, item.MatchExact)).ToArray()))));
        posClientApi.MapGet("/terminals", async (PosRegisterService service, CancellationToken ct) =>
            Results.Ok(await service.GetAccessibleRegistersAsync(ct)));
        posClientApi.MapGet("/payment-options", async (PosPaymentMethodService service, CancellationToken ct) =>
            Results.Ok(await service.GetAsync(includeInactive: false, ct)));
        posClientApi.MapGet("/ncf-types", async (NcfSequenceService service,
            OJunnySyS.Application.Abstractions.IBusinessClock clock, CancellationToken ct) =>
        {
            var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
            return Results.Ok((await service.GetAsync(ct))
                .Where(x => x.IsActive && !x.IsExhausted && x.ValidThrough >= today && x.Type is "B01" or "B02")
                .Select(x => x.Type).Distinct().Order().ToArray());
        });
        posClientApi.MapGet("/payment-options/{paymentMethodId:guid}/qr", async (Guid paymentMethodId, PosPaymentMethodService service,
            HttpContext httpContext, CancellationToken ct) =>
        {
            try
            {
                var svg = await service.GetQrCodeSvgAsync(paymentMethodId, ct);
                httpContext.Response.Headers["Cache-Control"] = "private, no-store";
                return Results.Content(svg, "image/svg+xml; charset=utf-8");
            }
            catch (DomainException)
            {
                return Results.NotFound();
            }
        });
        posClientApi.MapGet("/sellers", async (TenantUserService service, CancellationToken ct) =>
            Results.Ok(await service.GetActiveSalespeopleAsync(ct)));
        posClientApi.MapGet("/business-settings", async (TenantSettingsService service, CancellationToken ct) =>
            Results.Ok(await service.GetAsync(ct)));
        posClientApi.MapPost("/receipt-settings", async (UpdateReceiptQuickSettingsRequest request, TenantSettingsService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.UpdateReceiptQuickSettingsAsync(request, ct)); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["printing"] = [ex.Message] }); }
        }).RequireAuthorization("CompanyManage");
posClientApi.MapGet("/price-lists", async (PriceListService service, CancellationToken ct) =>
    Results.Ok(await service.GetAsync(includeInactive: false, ct)));
posClientApi.MapGet("/customers", async (string? search, int? page, int? pageSize, CustomerService service, CancellationToken ct) =>
    Results.Ok(await service.GetPosLookupPageAsync(search, page ?? 1, pageSize ?? 25, ct)));
posClientApi.MapGet("/customers/{customerId:guid}", async (Guid customerId, CustomerService service, CancellationToken ct) =>
{
    var customer = await service.GetPosLookupAsync(customerId, ct);
    return customer is null ? Results.NotFound() : Results.Ok(customer);
});
posClientApi.MapGet("/devices", async (PosOfflineDeviceService service, CancellationToken ct) =>
    Results.Ok(await service.GetMineAsync(ct)));
posClientApi.MapPost("/devices", async (RegisterPosOfflineDeviceRequest request, PosOfflineDeviceService service, CancellationToken ct) =>
{
    try { var device = await service.RegisterAsync(request, ct); return Results.Created($"/api/v1/pos/client/devices/{device.DeviceId:D}", device); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["device"] = [ex.Message] }); }
}).RequireRateLimiting("pos-device-registration");
posClientApi.MapPost("/devices/{deviceId:guid}/revoke", async (Guid deviceId, RevokePosOfflineDeviceRequest request, PosOfflineDeviceService service, CancellationToken ct) =>
{
    try { await service.RevokeAsync(deviceId, request, ct); return Results.NoContent(); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["device"] = [ex.Message] }); }
});
posClientApi.MapPost("/offline-checkout", async (OfflineCheckoutRequest request, PosOfflineDeviceService service, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await service.CheckoutAsync(request, store, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["checkout"] = [ex.Message] }); }
});
posClientApi.MapGet("/warehouses/{warehouseId:guid}/products", async (Guid warehouseId, string? search, Guid? priceListId, ProductCatalogService products, CancellationToken ct) =>
    Results.Ok(await products.SearchInWarehouseAsync(search, warehouseId, priceListId, ct)));

    }
}
