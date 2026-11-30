using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Endpoints;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();api.MapGet("/reports/financial-statements.csv", async (DateOnly from, DateOnly to, AccountingService accounting, CancellationToken ct) =>
{
    try
    {
        var profit = await accounting.GetProfitAndLossAsync(from, to, ct);
        var position = await accounting.GetFinancialPositionAsync(to, ct);
        var periodDays = to.DayNumber - from.DayNumber + 1;
        var previousTo = from.AddDays(-1);
        var previousFrom = previousTo.AddDays(-(periodDays - 1));
        var comparisonProfit = await accounting.GetProfitAndLossAsync(previousFrom, previousTo, ct);
        var comparisonPosition = await accounting.GetFinancialPositionAsync(to.AddYears(-1), ct);
        var fileName = $"ojunny-estados-financieros-{from:yyyyMMdd}-{to:yyyyMMdd}.csv";
        return Results.File(FinancialStatementsCsvWriter.Write(profit, position, comparisonProfit, comparisonPosition),
            "text/csv; charset=utf-8", fileName);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/cash-flow.csv", async (DateOnly from, DateOnly to, AccountingService accounting, CancellationToken ct) =>
{
    try
    {
        var report = await accounting.GetCashFlowAsync(from, to, ct);
        return Results.File(CashFlowCsvWriter.Write(report), "text/csv; charset=utf-8", $"ojunny-flujo-efectivo-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/cost-centers", async (DateOnly from, DateOnly to, AccountingService accounting, CancellationToken ct) =>
{
    try { return Results.Ok(await accounting.GetCostCenterSalesAsync(from, to, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/cost-centers.csv", async (DateOnly from, DateOnly to, AccountingService accounting, CancellationToken ct) =>
{
    try
    {
        var report = await accounting.GetCostCenterSalesAsync(from, to, ct);
        return Results.File(CostCenterSalesCsvWriter.Write(report), "text/csv; charset=utf-8", $"ojunny-ventas-centros-costo-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/sales", async (DateOnly from, DateOnly to, Guid? warehouseId, Guid? sellerUserId, string? documentNumber, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.GetSalesReportAsync(from, to, warehouseId, sellerUserId, documentNumber, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/sales.csv", async (DateOnly from, DateOnly to, Guid? warehouseId, Guid? sellerUserId, string? documentNumber, StoreService store, CancellationToken ct) =>
{
    try
    {
        var report = await store.GetSalesReportAsync(from, to, warehouseId, sellerUserId, documentNumber, ct);
        var fileName = $"ojunny-ventas-{from:yyyyMMdd}-{to:yyyyMMdd}.csv";
        return Results.File(SalesReportCsvWriter.Write(report), "text/csv; charset=utf-8", fileName);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/payables-aging", async (DateOnly? asOf, int? page, int? pageSize, PayablesService payables, CancellationToken ct) =>
    Results.Ok(await payables.GetAgingPageAsync(asOf, page ?? 1, pageSize ?? 50, ct)))
    .RequireAuthorization("PayablesRead");
api.MapGet("/reports/receivables-aging", async (DateOnly? asOf, int? page, int? pageSize, ReceivablesService receivables, CancellationToken ct) =>
    Results.Ok(await receivables.GetAgingPageAsync(asOf, page ?? 1, pageSize ?? 50, ct)))
    .RequireAuthorization("ReceivablesRead");
api.MapGet("/customers/{id:guid}/statement", async (Guid id, DateOnly from, DateOnly to, CustomerService customers, CancellationToken ct) =>
{
    try { return Results.Ok(await customers.GetStatementAsync(id, from, to, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["statement"] = [ex.Message] }); }
}).RequireAuthorization("CustomerStatementRead");
api.MapGet("/customers/{id:guid}/statement.csv", async (Guid id, DateOnly from, DateOnly to, CustomerService customers, IBusinessClock clock, CancellationToken ct) =>
{
    try
    {
        var statement = await customers.GetStatementAsync(id, from, to, ct);
        return Results.File(CustomerStatementCsvWriter.Write(statement, clock), "text/csv; charset=utf-8", $"ojunny-estado-cuenta-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["statement"] = [ex.Message] }); }
}).RequireAuthorization("CustomerStatementRead");

    }
}
