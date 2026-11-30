using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class CustomerAdvanceEndpoints
{
    public static void MapCustomerAdvanceEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/customer-advances").RequireAuthorization("ReceivablesRead");
        group.MapGet("/", async (string? search, CustomerAdvanceService service, CancellationToken ct) =>
            Results.Ok(await service.GetAvailableAsync(search, ct)));
        group.MapGet("/customers/{customerId:guid}/open-sales", async (Guid customerId, CustomerAdvanceService service, CancellationToken ct) =>
            Results.Ok(await service.GetOpenSalesAsync(customerId, ct)));
        group.MapGet("/applications", async (int? limit, CustomerAdvanceService service, CancellationToken ct) =>
            Results.Ok(await service.GetRecentApplicationsAsync(limit ?? 50, ct)));
        group.MapPost("/", async (CreateCustomerAdvanceRequest request, ClaimsPrincipal user, CustomerAdvanceService service, CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Results.Unauthorized();
                var advance = await service.RegisterAsync(request, actorId, ct);
                return Results.Created($"/api/v1/customer-advances/{advance.Id:D}", advance);
            }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["customerAdvance"] = [ex.Message] }); }
        });
        group.MapPost("/applications", async (CreateCustomerAdvanceApplicationRequest request, ClaimsPrincipal user, CustomerAdvanceService service, CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Results.Unauthorized();
                return Results.Ok(await service.ApplyAsync(request, actorId, ct));
            }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["customerAdvanceApplication"] = [ex.Message] }); }
        });
    }
}
