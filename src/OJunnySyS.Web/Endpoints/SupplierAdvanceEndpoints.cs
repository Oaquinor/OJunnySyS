using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class SupplierAdvanceEndpoints
{
    public static void MapSupplierAdvanceEndpoints(this WebApplication app)
    {
        var advances = app.MapGroup("/api/v1/supplier-advances").RequireAuthorization("SupplierPayments");
        advances.MapGet("/", async (string? search, SupplierAdvanceService service, CancellationToken ct) =>
            Results.Ok(await service.GetAvailableAsync(search, ct)));
        advances.MapGet("/applications", async (int? limit, SupplierAdvanceService service, CancellationToken ct) =>
            Results.Ok(await service.GetRecentApplicationsAsync(limit ?? 50, ct)));
        advances.MapGet("/suppliers/{supplierId:guid}/open-invoices", async (Guid supplierId, SupplierAdvanceService service, CancellationToken ct) =>
            Results.Ok(await service.GetOpenInvoicesForSupplierAsync(supplierId, ct)));
        advances.MapPost("/", async (CreateSupplierAdvanceRequest request, ClaimsPrincipal user, SupplierAdvanceService service, CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Results.Unauthorized();
                var advance = await service.RegisterAsync(request, actorId, ct);
                return Results.Created($"/api/v1/supplier-advances/{advance.Id}", advance);
            }
            catch (DomainException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplierAdvance"] = [ex.Message] });
            }
        });
        advances.MapPost("/applications", async (CreateSupplierAdvanceApplicationRequest request, ClaimsPrincipal user,
            SupplierAdvanceService service, CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Results.Unauthorized();
                return Results.Ok(await service.ApplyAsync(request, actorId, ct));
            }
            catch (DomainException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplierAdvanceApplication"] = [ex.Message] });
            }
        });
    }
}
