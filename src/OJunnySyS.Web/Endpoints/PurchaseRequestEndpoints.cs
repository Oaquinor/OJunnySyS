using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Web.Endpoints;

public static class PurchaseRequestEndpoints
{
    public static void MapPurchaseRequestEndpoints(this WebApplication app)
    {
        var path = "/api/v1/purchase-requests";
        var read = app.MapGroup(path).RequireAuthorization("PurchaseRequestsAccess");
        read.MapGet("/", async (string? search, PurchaseRequestStatus? status, int? page, int? pageSize,
            PurchaseRequestService service, CancellationToken ct) =>
            Results.Ok(await service.GetPageAsync(search, status, page ?? 1, pageSize ?? 25, ct)));

        var requests = app.MapGroup(path).RequireAuthorization("PurchasingWrite");
        requests.MapPost("/", async (CreatePurchaseRequest request, ClaimsPrincipal user, PurchaseRequestService service, CancellationToken ct) =>
        {
            try
            {
                var created = await service.CreateAsync(request, CurrentActorId(user), ct);
                return Results.Created($"/api/v1/purchase-requests/{created.Id}", created);
            }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["purchaseRequest"] = [ex.Message] }); }
        });

        requests.MapPost("/{id:guid}/submit", async (Guid id, PurchaseRequestDecisionRequest request, PurchaseRequestService service, CancellationToken ct) =>
            await ExecuteAsync(() => service.SubmitAsync(id, request.ExpectedRevision, ct)));
        requests.MapPost("/{id:guid}/cancel", async (Guid id, PurchaseRequestDecisionRequest request, PurchaseRequestService service, CancellationToken ct) =>
            await ExecuteAsync(() => service.CancelAsync(id, request.ExpectedRevision, ct)));
        requests.MapPost("/{id:guid}/convert", async (Guid id, ConvertPurchaseRequestRequest request, PurchaseRequestService service, CancellationToken ct) =>
            await ExecuteAsync(() => service.ConvertToOrderAsync(id, request, ct)));

        var approvals = app.MapGroup(path).RequireAuthorization("PurchasingApprove");
        approvals.MapPost("/{id:guid}/approve", async (Guid id, PurchaseRequestDecisionRequest request, ClaimsPrincipal user, PurchaseRequestService service, CancellationToken ct) =>
            await ExecuteAsync(() => service.ApproveAsync(id, CurrentActorId(user), request, ct)));
        approvals.MapPost("/{id:guid}/reject", async (Guid id, PurchaseRequestDecisionRequest request, ClaimsPrincipal user, PurchaseRequestService service, CancellationToken ct) =>
            await ExecuteAsync(() => service.RejectAsync(id, CurrentActorId(user), request, ct)));
    }

    private static async Task<IResult> ExecuteAsync(Func<Task<PurchaseRequestDto>> action)
    {
        try { return Results.Ok(await action()); }
        catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
        catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["purchaseRequest"] = [ex.Message] }); }
    }

    private static Guid CurrentActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}
