using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class ElectronicFiscalDocumentEndpoints
{
    public static IEndpointRouteBuilder MapElectronicFiscalDocumentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1/sales/{saleId:guid}/electronic-fiscal").RequireAuthorization("CompanyManage");
        api.MapGet("", async (Guid saleId, ElectronicFiscalDocumentService service, CancellationToken ct) =>
        {
            var result = await service.GetBySaleAsync(saleId, ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });
        api.MapPost("", async (Guid saleId, PrepareElectronicFiscalSaleRequest request,
            ElectronicFiscalDocumentService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.IssueConsumerInvoiceAsync(saleId, request, ct)); }
            catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["electronicFiscal"] = [ex.Message] }); }
        });
        endpoints.MapPost("/api/v1/electronic-fiscal/{id:guid}/query", async (Guid id,
            ElectronicFiscalDocumentService service, CancellationToken ct) =>
        {
            try { return Results.Ok(await service.QueryAsync(id, ct)); }
            catch (DomainException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization("CompanyManage");
        return endpoints;
    }
}
