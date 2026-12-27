using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Endpoints;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();
api.MapGet("/suppliers/{supplierId:guid}/statement", async (Guid supplierId, DateOnly from, DateOnly to, PayablesService payables, CancellationToken ct) =>
{
    try { return Results.Ok(await payables.GetSupplierStatementAsync(supplierId, from, to, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["statement"] = [ex.Message] }); }
}).RequireAuthorization("SupplierPayments");
api.MapGet("/suppliers/{supplierId:guid}/statement.csv", async (Guid supplierId, DateOnly from, DateOnly to,
    PayablesService payables, IBusinessClock clock, CancellationToken ct) =>
{
    try
    {
        var report = await payables.GetSupplierStatementAsync(supplierId, from, to, ct);
        return Results.File(SupplierStatementCsvWriter.Write(report, clock), "text/csv; charset=utf-8",
            $"ojunny-estado-proveedor-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["statement"] = [ex.Message] }); }
}).RequireAuthorization("SupplierPayments");

api.MapGet("/reports/exports", async (int? page, int? pageSize, AuditLogService audit, CancellationToken ct) =>
    Results.Ok(await audit.GetReportExportPageAsync(page ?? 1, pageSize ?? 50, ct))).RequireAuthorization("ReportsRead");
api.MapGet("/reports/financial-statements.csv", async (DateOnly from, DateOnly to, AccountingService accounting, AuditLogService audit, CancellationToken ct) =>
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
        var content = FinancialStatementsCsvWriter.Write(profit, position, comparisonProfit, comparisonPosition);
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.FinancialStatements, from, to), ct);
        return Results.File(content,
            "text/csv; charset=utf-8", fileName);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/cash-flow.csv", async (DateOnly from, DateOnly to, AccountingService accounting, AuditLogService audit, CancellationToken ct) =>
{
    try
    {
        var report = await accounting.GetCashFlowAsync(from, to, ct);
        var content = CashFlowCsvWriter.Write(report);
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.CashFlow, from, to), ct);
        return Results.File(content, "text/csv; charset=utf-8", $"ojunny-flujo-efectivo-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/cost-centers", async (DateOnly from, DateOnly to, AccountingService accounting, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    try
    {
        var report = await accounting.GetCostCenterSalesAsync(from, to, ct);
        await audit.RecordReportReadAsync(new ReportReadRequest(ReportExportType.CostCenterSales, from, to, CorrelationId: context.TraceIdentifier), ct);
        return Results.Ok(report);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/cost-centers.csv", async (DateOnly from, DateOnly to, AccountingService accounting, AuditLogService audit, CancellationToken ct) =>
{
    try
    {
        var report = await accounting.GetCostCenterSalesAsync(from, to, ct);
        var content = CostCenterSalesCsvWriter.Write(report);
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.CostCenterSales, from, to), ct);
        return Results.File(content, "text/csv; charset=utf-8", $"ojunny-ventas-centros-costo-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/sales", async (DateOnly from, DateOnly to, Guid? warehouseId, Guid? sellerUserId, string? documentNumber, StoreService store, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    try
    {
        var report = await store.GetSalesReportAsync(from, to, warehouseId, sellerUserId, documentNumber, ct);
        await audit.RecordReportReadAsync(new ReportReadRequest(ReportExportType.Sales, from, to,
            warehouseId is not null, sellerUserId is not null, !string.IsNullOrWhiteSpace(documentNumber), context.TraceIdentifier), ct);
        return Results.Ok(report);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/sales.csv", async (DateOnly from, DateOnly to, Guid? warehouseId, Guid? sellerUserId, string? documentNumber, StoreService store, IBusinessClock clock, AuditLogService audit, CancellationToken ct) =>
{
    try
    {
        var report = await store.GetSalesReportAsync(from, to, warehouseId, sellerUserId, documentNumber, ct);
        var fileName = $"ojunny-ventas-{from:yyyyMMdd}-{to:yyyyMMdd}.csv";
        var content = SalesReportCsvWriter.Write(report with
        {
            Documents = report.Documents?.Select(document => document with
            {
                Date = clock.ToBusinessTime(document.Date)
            }).ToArray()
        });
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.Sales, from, to,
            warehouseId is not null, sellerUserId is not null, !string.IsNullOrWhiteSpace(documentNumber)), ct);
        return Results.File(content, "text/csv; charset=utf-8", fileName);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/product-profitability.csv", async (DateOnly from, DateOnly to, Guid? warehouseId,
    StoreService store, AuditLogService audit, CancellationToken ct) =>
{
    try
    {
        var report = await store.GetProductProfitabilityReportAsync(from, to, warehouseId, ct);
        var content = ProductProfitabilityCsvWriter.Write(report);
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.ProductProfitability, from, to,
            HasWarehouseFilter: warehouseId is not null), ct);
        return Results.File(content, "text/csv; charset=utf-8",
            $"ojunny-rentabilidad-productos-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["period"] = [ex.Message] }); }
}).RequireAuthorization("ReportsRead");
api.MapGet("/reports/payables-aging.csv", async (DateOnly asOf, int? page, PayablesService service,
    IBusinessClock clock, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
    if (asOf.Year < 2 || asOf > today || page is < 1) return Results.BadRequest("Corte o página inválidos.");
    try
    {
        var report = await service.GetAgingPageAsync(asOf, page ?? 1, page.HasValue ? AgingCsv.PageSize : AgingCsv.Limit, ct);
        if (page.HasValue ? report.Page != page.Value : report.OpenItems != report.Items.Count)
            return Results.Conflict("Actualiza los saldos y descarga por página.");
        var bytes = AgingCsv.Write(report);
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.PayablesAging, asOf, asOf), ct);
        var suffix = page.HasValue ? $"-pagina-{report.Page}-de-{report.TotalPages}" : "";
        return Results.File(bytes, "text/csv; charset=utf-8", $"cxp-{asOf:yyyy-MM-dd}{suffix}.csv");
    }
    catch (DomainException ex) { return Results.BadRequest(ex.Message); }
}).RequireAuthorization("SupplierPayments");
api.MapGet("/reports/payables-aging", async (DateOnly? asOf, int? page, int? pageSize, PayablesService payables, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    try
    {
    var report = await payables.GetAgingPageAsync(asOf, page ?? 1, pageSize ?? 50, ct);
    await audit.RecordReportReadAsync(new ReportReadRequest(ReportExportType.PayablesAging, report.AsOfDate, report.AsOfDate, CorrelationId: context.TraceIdentifier), ct);
    return Results.Ok(report);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cutoff"] = [ex.Message] }); }
})
    .RequireAuthorization("PayablesRead");
api.MapGet("/reports/receivables-aging.csv", async (DateOnly asOf, int? page, ReceivablesService service,
    IBusinessClock clock, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
    if (asOf.Year < 2 || asOf > today || page is < 1) return Results.BadRequest("Corte o página inválidos.");
    try
    {
        var report = await service.GetAgingPageAsync(asOf, page ?? 1, page.HasValue ? AgingCsv.PageSize : AgingCsv.Limit, ct);
        if (page.HasValue ? report.Page != page.Value : report.OpenInvoices != report.Items.Count)
            return Results.Conflict("Actualiza los saldos y descarga por página.");
        var bytes = AgingCsv.Write(report);
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.ReceivablesAging, asOf, asOf), ct);
        var suffix = page.HasValue ? $"-pagina-{report.Page}-de-{report.TotalPages}" : "";
        return Results.File(bytes, "text/csv; charset=utf-8", $"cxc-{asOf:yyyy-MM-dd}{suffix}.csv");
    }
    catch (DomainException ex) { return Results.BadRequest(ex.Message); }
}).RequireAuthorization("ReceivablesView");
api.MapGet("/reports/receivables-aging", async (DateOnly? asOf, int? page, int? pageSize, ReceivablesService receivables, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    try
    {
    var report = await receivables.GetAgingPageAsync(asOf, page ?? 1, pageSize ?? 50, ct);
    await audit.RecordReportReadAsync(new ReportReadRequest(ReportExportType.ReceivablesAging, report.AsOfDate, report.AsOfDate, CorrelationId: context.TraceIdentifier), ct);
    return Results.Ok(report);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cutoff"] = [ex.Message] }); }
})
    .RequireAuthorization("ReceivablesView");
api.MapGet("/customers/{id:guid}/statement", async (Guid id, DateOnly from, DateOnly to, CustomerService customers, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    try
    {
        var statement = await customers.GetStatementAsync(id, from, to, ct);
        await audit.RecordCustomerStatementReadAsync(new CustomerStatementReadRequest(id, from, to, context.TraceIdentifier), ct);
        return Results.Ok(statement);
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["statement"] = [ex.Message] }); }
}).RequireAuthorization("CustomerStatementRead");
api.MapGet("/customers/{id:guid}/statement.csv", async (Guid id, DateOnly from, DateOnly to, CustomerService customers, IBusinessClock clock, AuditLogService audit, CancellationToken ct) =>
{
    try
    {
        var statement = await customers.GetStatementAsync(id, from, to, ct);
        var content = CustomerStatementCsvWriter.Write(statement, clock);
        await audit.RecordReportExportAsync(new ReportExportRequest(ReportExportType.CustomerStatement, from, to, HasCustomerFilter: true), ct);
        return Results.File(content, "text/csv; charset=utf-8", $"ojunny-estado-cuenta-{to:yyyyMMdd}.csv");
    }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["statement"] = [ex.Message] }); }
}).RequireAuthorization("CustomerStatementRead");

    }
}
