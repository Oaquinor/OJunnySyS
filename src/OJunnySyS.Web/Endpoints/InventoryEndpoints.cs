using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Endpoints;

public static class InventoryEndpoints
{
    public static void MapInventoryEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();
        var posRegisters = api.MapGroup("/pos/registers").RequireAuthorization("PosConfigure");
posRegisters.MapGet("", async (bool? includeInactive, PosRegisterService service, CancellationToken ct) =>
    Results.Ok(await service.GetRegistersAsync(includeInactive ?? true, ct)));
posRegisters.MapPost("", async (CreatePosRegisterRequest request, PosRegisterService service, CancellationToken ct) =>
{
    try { var register = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/pos/registers/{register.Id}", register); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["register"] = [ex.Message] }); }
});
posRegisters.MapPut("/{id:guid}", async (Guid id, UpdatePosRegisterRequest request, PosRegisterService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["register"] = [ex.Message] }); }
});
posRegisters.MapPatch("/{id:guid}/activation", async (Guid id, SetPosRegisterActiveRequest request, PosRegisterService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.SetActiveAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["register"] = [ex.Message] }); }
});
var warehouses = api.MapGroup("/inventory/warehouses").RequireAuthorization("InventoryManage");
warehouses.MapGet("", async (bool? includeInactive, WarehouseService service, CancellationToken ct) =>
    Results.Ok(await service.GetAsync(includeInactive ?? true, ct)));
warehouses.MapPost("", async (CreateWarehouseRequest request, WarehouseService service, CancellationToken ct) =>
{
    try { var warehouse = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/inventory/warehouses/{warehouse.Id}", warehouse); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["warehouse"] = [ex.Message] }); }
});
warehouses.MapPut("/{id:guid}", async (Guid id, UpdateWarehouseRequest request, WarehouseService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["warehouse"] = [ex.Message] }); }
});
warehouses.MapPatch("/{id:guid}/activation", async (Guid id, SetWarehouseActiveRequest request, WarehouseService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.SetActiveAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["warehouse"] = [ex.Message] }); }
});
var inventoryKardex = api.MapGroup("/inventory/kardex").RequireAuthorization("InventoryManage");
inventoryKardex.MapGet("", async (Guid productId, Guid warehouseId, DateOnly from, DateOnly to, int? page,
    InventoryOperationsService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.GetKardexPageAsync(productId, warehouseId, from, to, page ?? 1, 50, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["kardex"] = [ex.Message] }); }
});
inventoryKardex.MapGet("/export.csv", async (Guid productId, Guid warehouseId, DateOnly from, DateOnly to, int? page,
    InventoryOperationsService service, IBusinessClock clock, CancellationToken ct) =>
{
    try
    {
        var report = await service.GetKardexPageAsync(productId, warehouseId, from, to, page ?? 1, 50, ct);
        return Results.File(InventoryKardexCsvWriter.Write(report, clock), "text/csv; charset=utf-8",
            $"ojunny-kardex-{from:yyyyMMdd}-{to:yyyyMMdd}-pagina-{report.Page}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["kardex"] = [ex.Message] }); }
});
var inventoryAdjustments = api.MapGroup("/inventory/adjustments").RequireAuthorization("InventoryManage");
inventoryAdjustments.MapGet("", async (int? count, InventoryOperationsService service, CancellationToken ct) =>
    Results.Ok(await service.GetAdjustmentsAsync(count ?? 100, ct)));
inventoryAdjustments.MapPost("", async (InventoryAdjustmentRequest request, ClaimsPrincipal user, InventoryOperationsService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.AdjustAsync(request, CurrentActorId(user), ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["adjustment"] = [ex.Message] }); }
});
api.MapPost("/inventory/transfers", async (InventoryTransferRequest request, InventoryOperationsService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.TransferAsync(request, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["inventory"] = [ex.Message] }); }
}).RequireAuthorization("InventoryManage");
    }

    private static Guid CurrentActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}
