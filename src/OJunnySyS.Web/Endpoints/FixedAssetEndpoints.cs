using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class FixedAssetEndpoints
{
    public static void MapFixedAssetEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/fixed-assets").RequireAuthorization("AccountingManage");

        api.MapGet("/", async (string? search, FixedAssetService service, CancellationToken ct) =>
            Results.Ok(await service.SearchAsync(search, ct)));

        api.MapGet("/summary", async (string? search, FixedAssetService service, CancellationToken ct) =>
            Results.Ok(await service.GetSummaryAsync(search, ct)));

        api.MapGet("/{id:guid}", async (Guid id, FixedAssetService service, CancellationToken ct) =>
        {
            var asset = await service.GetAsync(id, ct);
            return asset is null ? Results.NotFound() : Results.Ok(asset);
        });

        api.MapGet("/{id:guid}/depreciation-preview", async (Guid id, FixedAssetService service, CancellationToken ct) =>
        {
            var preview = await service.PreviewAsync(id, ct);
            return preview is null ? Results.NotFound() : Results.Ok(preview);
        });

        api.MapGet("/{id:guid}/depreciation-draft", async (Guid id, int sequence, Guid expenseAccountId,
            Guid accumulatedAccountId, FixedAssetService service, AccountingService accounting, CancellationToken ct) =>
        {
            try
            {
                var asset = await service.GetAsync(id, ct);
                if (asset is null) return Results.NotFound();
                if (!asset.IsActive) return Results.ValidationProblem(new Dictionary<string, string[]> { ["asset"] = ["El activo está inactivo."] });
                var preview = await service.PreviewAsync(id, ct);
                if (preview is null) return Results.NotFound();
                var accounts = await accounting.GetChartOfAccountsAsync(ct: ct);
                return Results.Ok(FixedAssetAccountingDraft.Build(preview, sequence, expenseAccountId, accumulatedAccountId, accounts));
            }
            catch (DomainException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["draft"] = [ex.Message] });
            }
        });

        api.MapGet("/{id:guid}/approval", async (Guid id, FixedAssetService service, CancellationToken ct) =>
        {
            try { var approval = await service.GetApprovalAsync(id, ct); return approval is null ? Results.NotFound() : Results.Ok(approval); }
            catch (OJunnySyS.Domain.Tenancy.TenantAccessException) { return Results.Forbid(); }
        });
        api.MapPost("/{id:guid}/approval", async (Guid id, ApproveFixedAssetRequest request, FixedAssetService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.ApproveAsync(id, request, ct)); }
            catch (OJunnySyS.Domain.Tenancy.TenantAccessException) { return Results.Forbid(); }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string,string[]> { ["approval"] = [ex.Message] }); }
        });

        api.MapPost("/", async (CreateFixedAssetRequest request, FixedAssetService service, CancellationToken ct) =>
        {
            try
            {
                var asset = await service.CreateAsync(request, ct);
                return Results.Created($"/api/v1/fixed-assets/{asset.Id}", asset);
            }
            catch (DomainException ex)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["asset"] = [ex.Message] });
            }
        });

        api.MapPut("/{id:guid}", async (Guid id, UpdateFixedAssetRequest request, FixedAssetService service, CancellationToken ct) =>
        {
            try
            {
                var asset = await service.UpdateAsync(id, request, ct);
                return asset is null ? Results.NotFound() : Results.Ok(asset);
            }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["asset"] = [ex.Message] }); }
        });

        api.MapPatch("/{id:guid}/status", async (Guid id, SetFixedAssetActiveRequest request, FixedAssetService service, CancellationToken ct) =>
        {
            try
            {
                var asset = await service.SetActiveAsync(id, request, ct);
                return asset is null ? Results.NotFound() : Results.Ok(asset);
            }
            catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["asset"] = [ex.Message] }); }
        });
    }
}
