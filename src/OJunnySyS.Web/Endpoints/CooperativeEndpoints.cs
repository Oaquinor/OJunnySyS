using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
namespace OJunnySyS.Web.Endpoints;
public static class CooperativeEndpoints
{
    public static void MapCooperativeEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/cooperative").RequireAuthorization("CooperativeRead");
        api.MapGet("/", async (string? search, int? page, CooperativeService service, CancellationToken ct) => Results.Ok(await service.LoadAsync(search, page ?? 1, ct)));
        api.MapGet("/options/{kind}", async (string kind, string? search, int? page, Guid? selectedId, CooperativeService service, CancellationToken ct) => Results.Ok(await service.LookupAsync(kind, search, page ?? 1, selectedId, ct)));
        api.MapGet("/accounts/{id:guid}/statement", async (Guid id, CooperativeService service, CancellationToken ct) => Results.Ok(await service.StatementAsync(id, ct)));
        api.MapPost("/members", (CreateCooperativeMemberRequest request, CooperativeService service, CancellationToken ct) => CreateAsync(() => service.AddMemberAsync(request, ct)));
        api.MapPost("/accounts", (CreateCooperativeAccountRequest request, CooperativeService service, CancellationToken ct) => CreateAsync(() => service.AddAccountAsync(request, ct)));
        api.MapPost("/bank-accounts", (CreateCooperativeBankAccountRequest request, CooperativeService service, CancellationToken ct) => CreateAsync(() => service.AddBankAccountAsync(request, ct)));
        api.MapPost("/movements", (CreateCooperativeMovementRequest request, CooperativeService service, CancellationToken ct) => CreateAsync(() => service.DraftMovementAsync(request, ct)));
        api.MapPost("/movements/{id:guid}/confirm", (Guid id, ConfirmCooperativeMovementRequest request, CooperativeService service, CancellationToken ct) => ChangeAsync(() => service.ConfirmMovementAsync(id, request, ct)));
        api.MapPost("/movements/{id:guid}/cancel", (Guid id, CooperativeRevisionRequest request, CooperativeService service, CancellationToken ct) => ChangeAsync(() => service.CancelMovementAsync(id, request.ExpectedRevision, ct)));
        api.MapPost("/loans", (CreateCooperativeLoanRequest request, CooperativeService service, CancellationToken ct) => CreateAsync(() => service.DraftLoanAsync(request, ct)));
        api.MapPost("/loans/{id:guid}/submit", (Guid id, CooperativeRevisionRequest request, CooperativeService service, CancellationToken ct) => ChangeAsync(() => service.SubmitLoanAsync(id, request.ExpectedRevision, ct)));
        api.MapPost("/loans/{id:guid}/review", (Guid id, ReviewCooperativeLoanRequest request, CooperativeService service, CancellationToken ct) => ChangeAsync(() => service.ReviewLoanAsync(id, request, ct)));
        api.MapPost("/loans/{id:guid}/cancel", (Guid id, CooperativeRevisionRequest request, CooperativeService service, CancellationToken ct) => ChangeAsync(() => service.CancelLoanAsync(id, request.ExpectedRevision, ct)));
    }
    private static async Task<IResult> CreateAsync(Func<Task<Guid>> action)
    {
        try { return Results.Ok(new { id = await action() }); }
        catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
        catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cooperative"] = [ex.Message] }); }
    }
    private static async Task<IResult> ChangeAsync(Func<Task> action)
    {
        try { await action(); return Results.NoContent(); }
        catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
        catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cooperative"] = [ex.Message] }); }
    }
}
