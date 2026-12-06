using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class ExpenseApprovalEndpoints
{
    public static void MapExpenseApprovalEndpoints(this WebApplication app)
    {
        var attachmentReads = app.MapGroup("/api/v1/expense-approvals").RequireAuthorization("ExpensesAccess");
        attachmentReads.MapGet("/{requestId:guid}/attachments/{attachmentId:guid}", async (Guid requestId, Guid attachmentId,
            ExpenseApprovalService service, AuditLogService audit, HttpContext context, CancellationToken ct) =>
        {
            try
            {
                var file = await service.GetAttachmentAsync(requestId, attachmentId, ct);
                await audit.RecordPrivateAttachmentReadAsync(new PrivateAttachmentReadRequest(attachmentId,
                    PrivateAttachmentKind.ExpenseApproval, context.TraceIdentifier), ct);
                context.Response.Headers.CacheControl = "private, no-store";
                context.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: false);
            }
            catch (DomainException) { return Results.NotFound(); }
        });

        var requests = app.MapGroup("/api/v1/expense-approvals").RequireAuthorization("ExpensesWrite");
        requests.MapGet("/", async (int? limit, ExpenseApprovalService service, CancellationToken ct) =>
            Results.Ok(await service.GetRecentAsync(limit ?? 100, ct)));
        requests.MapPost("/", async (CreateExpenseApprovalRequest request, ClaimsPrincipal user, ExpenseApprovalService service, CancellationToken ct) =>
        {
            try { var result = await service.CreateAsync(request, CurrentActorId(user), ct); return Results.Created($"/api/v1/expense-approvals/{result.Id}", result); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["expenseApproval"] = [ex.Message] }); }
        });
        requests.MapPost("/{requestId:guid}/attachments", async (Guid requestId,
            CreateExpenseApprovalAttachmentRequest request, ClaimsPrincipal user, ExpenseApprovalService service, CancellationToken ct) =>
        {
            try
            {
                if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Results.Unauthorized();
                return Results.Created($"/api/v1/expense-approvals/{requestId}/attachments",
                    await service.AddAttachmentAsync(requestId, request, actorId, ct));
            }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["attachment"] = [ex.Message] }); }
        });
        requests.MapPost("/{id:guid}/cancel", async (Guid id, long expectedRevision, ClaimsPrincipal user, ExpenseApprovalService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.CancelAsync(id, CurrentActorId(user), expectedRevision, ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["expenseApproval"] = [ex.Message] }); }
        });

        var decisions = app.MapGroup("/api/v1/expense-approvals").RequireAuthorization("ExpensesApprove");
        decisions.MapPost("/{id:guid}/approve", async (Guid id, DecideExpenseApprovalRequest request, ClaimsPrincipal user, ExpenseApprovalService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.ApproveAsync(id, CurrentActorId(user), request, ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["expenseApproval"] = [ex.Message] }); }
        });
        decisions.MapPost("/{id:guid}/reject", async (Guid id, DecideExpenseApprovalRequest request, ClaimsPrincipal user, ExpenseApprovalService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.RejectAsync(id, CurrentActorId(user), request, ct)); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["expenseApproval"] = [ex.Message] }); }
        });
    }

    private static Guid CurrentActorId(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}
