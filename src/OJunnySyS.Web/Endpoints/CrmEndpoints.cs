using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class CrmEndpoints
{
    public static void MapCrmEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();api.MapGet("/customers", async (string? search, CustomerService customers, CancellationToken ct) => Results.Ok(await customers.SearchAsync(search, ct)))
    .RequireAuthorization("CustomerManage");
api.MapGet("/customers/{id:guid}", async (Guid id, CustomerService customers, CancellationToken ct) =>
{
    var customer = await customers.GetAsync(id, ct);
    return customer is null ? Results.NotFound() : Results.Ok(customer);
}).RequireAuthorization("CustomerManage");
api.MapGet("/customers/{id:guid}/tags", async (Guid id, CustomerTagService tags, CancellationToken ct) => Results.Ok(await tags.GetCustomerTagsAsync(id, ct))).RequireAuthorization("CrmWrite");
api.MapPost("/customers/{id:guid}/tags", async (Guid id, AddCustomerTagRequest request, ClaimsPrincipal principal, CustomerTagService tags, CancellationToken ct) =>
{
    try { return Results.Ok(await tags.AddToCustomerAsync(id, request, CurrentActorId(principal), ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["tag"] = [ex.Message] }); }
}).RequireAuthorization("CrmWrite");
api.MapDelete("/customers/{id:guid}/tags/{tagId:guid}", async (Guid id, Guid tagId, CustomerTagService tags, CancellationToken ct) =>
{
    await tags.RemoveFromCustomerAsync(id, tagId, ct);
    return Results.NoContent();
}).RequireAuthorization("CrmWrite");
api.MapGet("/crm/tags", async (CustomerTagService tags, CancellationToken ct) => Results.Ok(await tags.GetTagsAsync(ct))).RequireAuthorization("CrmWrite");
var segments = api.MapGroup("/crm/segments").RequireAuthorization("CrmManage");
segments.MapGet("/", async (CustomerSegmentService service, CancellationToken ct) => Results.Ok(await service.GetSegmentsAsync(ct)));
segments.MapGet("/{id:guid}/customers", async (Guid id, int? offset, int? limit, CustomerSegmentService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.GetMembersAsync(id, offset ?? 0, limit ?? 25, ct)); }
    catch (DomainException ex) { return Results.NotFound(new { error = ex.Message }); }
});
segments.MapPost("/", async (CreateCustomerSegmentRequest request, CustomerSegmentService service, CancellationToken ct) =>
{
    try { var segment = await service.CreateAsync(request, ct); return Results.Created($"/api/v1/crm/segments/{segment.Id}", segment); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["segment"] = [ex.Message] }); }
});
segments.MapPut("/{id:guid}", async (Guid id, UpdateCustomerSegmentRequest request, CustomerSegmentService service, CancellationToken ct) =>
{
    try { return Results.Ok(await service.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["segment"] = [ex.Message] }); }
});
segments.MapDelete("/{id:guid}", async (Guid id, long expectedRevision, CustomerSegmentService service, CancellationToken ct) =>
{
    try { await service.DeleteAsync(id, expectedRevision, ct); return Results.NoContent(); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.NotFound(new { error = ex.Message }); }
});
api.MapGet("/crm/opportunities", async (Guid? customerId, CrmService crm, CancellationToken ct) => Results.Ok(await crm.GetOpportunitiesAsync(customerId, ct))).RequireAuthorization("CrmWrite");
api.MapGet("/crm/opportunities/page", async (Guid? customerId, int? page, int? pageSize, CrmService crm, CancellationToken ct) =>
    Results.Ok(await crm.GetOpportunitiesPageAsync(customerId, page ?? 1, pageSize ?? 25, ct))).RequireAuthorization("CrmWrite");
api.MapPost("/crm/opportunities", async (CreateOpportunityRequest request, CrmService crm, CancellationToken ct) =>
{
    try { var opportunity = await crm.CreateOpportunityAsync(request, ct); return Results.Created($"/api/v1/crm/opportunities/{opportunity.Id}", opportunity); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["opportunity"] = [ex.Message] }); }
}).RequireAuthorization("CrmWrite");
api.MapPatch("/crm/opportunities/{id:guid}/stage", async (Guid id, MoveOpportunityRequest request, CrmService crm, CancellationToken ct) =>
{
    try { return Results.Ok(await crm.MoveOpportunityAsync(id, request.Stage, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["opportunity"] = [ex.Message] }); }
}).RequireAuthorization("CrmWrite");
api.MapGet("/crm/activities", async (Guid? customerId, bool? openTasksOnly, CrmService crm, CancellationToken ct) => Results.Ok(await crm.GetActivitiesAsync(customerId, openTasksOnly ?? false, ct))).RequireAuthorization("CrmWrite");
api.MapGet("/crm/activities/page", async (Guid? customerId, bool? openTasksOnly, int? page, int? pageSize, CrmService crm, CancellationToken ct) =>
    Results.Ok(await crm.GetActivitiesPageAsync(customerId, openTasksOnly ?? false, page ?? 1, pageSize ?? 25, ct))).RequireAuthorization("CrmWrite");
api.MapPost("/crm/activities", async (CreateCrmActivityRequest request, ClaimsPrincipal user, CrmService crm, CancellationToken ct) =>
{
    try { var activity = await crm.CreateActivityAsync(request, CurrentActorId(user), ct); return Results.Created($"/api/v1/crm/activities/{activity.Id}", activity); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["activity"] = [ex.Message] }); }
}).RequireAuthorization("CrmWrite");
api.MapPut("/crm/activities/{id:guid}/task", async (Guid id, UpdateCrmTaskRequest request, CrmService crm, CancellationToken ct) =>
{
    try { return Results.Ok(await crm.UpdateTaskAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["task"] = [ex.Message] }); }
}).RequireAuthorization("CrmWrite");
api.MapPost("/crm/activities/{id:guid}/complete", async (Guid id, CrmService crm, CancellationToken ct) =>
{
    try { return Results.Ok(await crm.CompleteTaskAsync(id, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["task"] = [ex.Message] }); }
}).RequireAuthorization("CrmWrite");
    }

    private static Guid CurrentActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}
