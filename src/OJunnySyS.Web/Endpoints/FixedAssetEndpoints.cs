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
