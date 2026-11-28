using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Web.Endpoints;

public static class TenantAdministrationEndpoints
{
    public static void MapTenantAdministrationEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();
        var tenantUsers = api.MapGroup("/users").RequireAuthorization("TenantUserManagement");
tenantUsers.MapGet("", async (TenantUserService service, CancellationToken ct) => Results.Ok(await service.GetUsersAsync(ct)));
tenantUsers.MapGet("/roles", async (TenantRoleService service, CancellationToken ct) => Results.Ok(await service.GetRolesAsync(ct)));
tenantUsers.MapGet("/permissions", (TenantRoleService service) => Results.Ok(service.GetPermissionCatalog()));
tenantUsers.MapPost("/roles", async (CreateTenantRoleRequest request, TenantRoleService service, CancellationToken ct) =>
{
    try { var role = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/users/roles/{role.Id}", role); }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
    catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
});
tenantUsers.MapPut("/roles/{id:guid}", async (Guid id, UpdateTenantRoleRequest request, TenantRoleService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
    catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
});
tenantUsers.MapPatch("/roles/{id:guid}/activation", async (Guid id, SetTenantRoleActiveRequest request, TenantRoleService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.SetActiveAsync(id, request, ct)); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
    catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
});
tenantUsers.MapDelete("/roles/{id:guid}", async (Guid id, TenantRoleService service, CancellationToken ct) =>
{
    try { await service.DeleteAsync(id, ct); return Results.NoContent(); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
    catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
});
tenantUsers.MapPost("", async (CreateTenantUserRequest request, HttpRequest httpRequest, TenantUserService service, CancellationToken ct) =>
{
    try { return Results.Created("/api/v1/users", await service.InviteAsync(request, $"{httpRequest.Scheme}://{httpRequest.Host}", allowLocalLink: false, ct: ct)); }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
    catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
});
tenantUsers.MapPost("/{id:guid}/activation", async (Guid id, SetTenantUserActiveRequest request, ClaimsPrincipal principal, TenantUserService service, CancellationToken ct) =>
{
    if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Results.Unauthorized();
    try { return Results.Ok(await service.SetActiveAsync(id, actorId, request.IsActive, ct)); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
    catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
});
tenantUsers.MapPut("/{id:guid}/roles", async (Guid id, SetTenantUserRolesRequest request, TenantUserService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.SetRolesAsync(id, request.RoleIds, ct)); }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
    catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
});

    }
}
