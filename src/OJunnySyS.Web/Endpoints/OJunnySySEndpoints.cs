using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Web.Components;
using OJunnySyS.Web.Identity;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Endpoints;

public sealed record CreateCustomerRequest(string FirstName, string LastName, string Email, string Phone, string? Company,
    string? TaxIdentifier = null, string? BillingAddress = null, string? City = null, string? Province = null,
    string? PostalCode = null, string? Notes = null);
public sealed record CreateProductRequest(string Sku, string Name, string Category, decimal UnitPrice, int StockOnHand, string? Barcode, decimal? TaxRateOverride = null, decimal? InitialUnitCost = null, Guid? TaxProfileId = null, string? ImageUrl = null, Guid? InitialWarehouseId = null, Guid? ProductCategoryId = null);

public static class OJunnySySEndpointExtensions
{
    public static void MapOJunnySySEndpoints(this WebApplication app)
    {
        app.MapOJunnySySHealthEndpoints();
        app.MapDgiiIncomingFiscalEndpoints();
        app.MapDgiiIncomingFiscalManagementEndpoints();
        app.MapGet("/account/denied", () => Results.Content("<h1>Acceso denegado</h1><p>Tu cuenta no tiene permiso para esta sección.</p><a href='/'>Volver</a>", "text/html"));
app.MapGet("/media/products/{fileName}", (string fileName, ProductImageStorage storage, HttpContext context) =>
{
    if (!storage.TryResolve(fileName, out var path, out var contentType)) return Results.NotFound();
    context.Response.Headers.CacheControl = "private, no-store";
    return Results.File(path, contentType, enableRangeProcessing: false);
})
    .RequireAuthorization("SalesRead");
app.MapControllers();

app.MapCatalogConfigurationEndpoints();
var api = app.MapGroup("/api/v1").RequireAuthorization();
api.MapGet("/hr/evidence/{id:guid}", async (Guid id, IRecruitmentRepository hiring, HttpResponse response) =>
{
    response.Headers.CacheControl = "private, no-store";
    response.Headers["X-Content-Type-Options"] = "nosniff";
    try { return Results.File(await hiring.DownloadAsync(id), "application/octet-stream", $"evidencia-{id:N}.pdf"); }
    catch (DomainException) { return Results.NotFound(); }
}).RequireAuthorization("RecruitmentRead");
app.MapPosClientEndpoints();
app.MapTenantAdministrationEndpoints();
app.MapInventoryEndpoints();
app.MapFixedAssetEndpoints();
app.MapCooperativeEndpoints();
api.MapGet("/products", async (string? search, bool? includeInactive, ClaimsPrincipal principal, ProductCatalogService catalog, CancellationToken ct) =>
{
    var canSeeInactive = principal.HasClaim(TenantPermissions.ClaimType, TenantPermissions.ProductsManage);
    return Results.Ok(await catalog.SearchAsync(search, includeInactive == true && canSeeInactive, ct));
}).RequireAuthorization("CatalogWrite");
api.MapGet("/products/catalog", async (string? search, bool? includeInactive, int? page, int? pageSize, ClaimsPrincipal principal, ProductCatalogService catalog, CancellationToken ct) =>
{
    var canSeeInactive = principal.HasClaim(TenantPermissions.ClaimType, TenantPermissions.ProductsManage);
    return Results.Ok(await catalog.GetPageAsync(search, includeInactive == true && canSeeInactive, page ?? 1, pageSize ?? 25, ct));
}).RequireAuthorization("CatalogWrite");
app.MapCrmEndpoints();
app.MapPosSalesEndpoints();
app.MapSalesInvoiceEndpoints();
        app.MapElectronicFiscalDocumentEndpoints();
app.MapPurchaseRequestEndpoints();
app.MapSupplierInvoiceEndpoints();
app.MapSupplierCreditNoteEndpoints();
app.MapSupplierAdvanceEndpoints();
        app.MapExpenseApprovalEndpoints();
        app.MapAttachmentRetentionEndpoints();
app.MapCustomerAdvanceEndpoints();
app.MapAuditEndpoints();
api.MapGet("/sales", async (int? limit, StoreService store, CancellationToken ct) => Results.Ok(await store.GetRecentSalesAsync(limit ?? 50, ct))).RequireAuthorization("SalesRead");
api.MapGet("/dashboard", async (StoreService store, CancellationToken ct) => Results.Ok(await store.GetDashboardAsync(ct)))
    .RequireAuthorization("DashboardRead");
app.MapReportEndpoints();
api.MapPost("/sales/{id:guid}/receipts", async (Guid id, CustomerReceiptRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.RecordCustomerReceiptAsync(id, CurrentActorId(user), request, ct)); }
    catch (DomainException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization("ReceivablesCollect");
api.MapPost("/sales/{id:guid}/returns", async (Guid id, CreateSaleReturnRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.ReturnSaleAsync(id, CurrentActorId(user), request, ct)); }
    catch (DomainException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization("SalesReturn");
api.MapPost("/customers", async (CreateCustomerRequest request, CustomerService customers, CancellationToken ct) =>
{
    try { return Results.Created("/api/v1/customers", await customers.CreateAsync(request.FirstName, request.LastName, request.Email, request.Phone, request.Company,
        request.TaxIdentifier, request.BillingAddress, request.City, request.Province, request.PostalCode, request.Notes, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["customer"] = [ex.Message] }); }
}).RequireAuthorization("CustomerManage");
api.MapPut("/customers/{id:guid}", async (Guid id, UpdateCustomerRequest request, CustomerService customers, CancellationToken ct) =>
{
    try { return Results.Ok(await customers.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["customer"] = [ex.Message] }); }
}).RequireAuthorization("CustomerManage");
api.MapDelete("/customers/{id:guid}", async (Guid id, long expectedRevision, CustomerService customers, CancellationToken ct) =>
{
    try { return Results.Ok(await customers.DeactivateAsync(id, expectedRevision, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["customer"] = [ex.Message] }); }
}).RequireAuthorization("CustomerManage");
api.MapGet("/customers/catalog", async (string? search, int? page, int? pageSize, CustomerService customers, CancellationToken ct) =>
    Results.Ok(await customers.GetPageAsync(search, page ?? 1, pageSize ?? 25, ct))).RequireAuthorization("CustomerManage");
api.MapGet("/product-categories", async (bool? includeInactive, ProductCategoryService service, CancellationToken ct) => Results.Ok(await service.GetAsync(includeInactive ?? false, ct))).RequireAuthorization("CatalogWrite");
api.MapPost("/product-categories", async (CreateProductCategoryRequest request, ProductCategoryService service, CancellationToken ct) =>
{
    try { return Results.Created("/api/v1/product-categories", await service.CreateAsync(request, ct)); }
    catch (DomainException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization("CatalogWrite");

api.MapPost("/products", async (CreateProductRequest request, ProductCatalogService catalog, CancellationToken ct) =>
{
    try { var product = await catalog.CreateAsync(request.Sku, request.Name, request.Category, request.UnitPrice, request.StockOnHand, request.Barcode, request.TaxRateOverride, request.InitialUnitCost, request.TaxProfileId, request.ImageUrl, request.InitialWarehouseId, request.ProductCategoryId, ct); return Results.Created($"/api/v1/products/{product.Id}", product); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["product"] = [ex.Message] }); }
}).RequireAuthorization("CatalogWrite");
api.MapPut("/products/{id:guid}", async (Guid id, UpdateProductRequest request, ProductCatalogService catalog, CancellationToken ct) =>
{
    try { return Results.Ok(await catalog.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["product"] = [ex.Message] }); }
}).RequireAuthorization("CatalogWrite");
api.MapPatch("/products/{id:guid}/activation", async (Guid id, SetProductActiveRequest request, ProductCatalogService catalog, CancellationToken ct) =>
{
    try { return Results.Ok(await catalog.SetActiveAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["product"] = [ex.Message] }); }
}).RequireAuthorization("CatalogWrite");
api.MapPost("/pos/checkout", async (CheckoutRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    if (request.OfflineDeviceId is not null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["offlineDeviceId"] = ["Este campo solo se admite en el endpoint de checkout con firma del dispositivo."] });
    try { return Results.Ok(await store.CheckoutAsync(request, CurrentActorId(user), ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["checkout"] = [ex.Message] }); }
}).RequireAuthorization("Checkout");
api.MapGet("/suppliers", async (string? search, SupplierService suppliers, CancellationToken ct) => Results.Ok(await suppliers.SearchAsync(search, ct))).RequireAuthorization("PurchasingWrite");
api.MapGet("/suppliers/catalog", async (string? search, bool? includeInactive, int? page, int? pageSize, SupplierService suppliers, CancellationToken ct) =>
    Results.Ok(await suppliers.GetPageAsync(search, includeInactive == true, page ?? 1, pageSize ?? 25, ct))).RequireAuthorization("PurchasingWrite");
api.MapGet("/suppliers/summary", async (SupplierService suppliers, CancellationToken ct) =>
    Results.Ok(await suppliers.GetSummaryAsync(ct))).RequireAuthorization("PurchasingWrite");
api.MapPost("/suppliers", async (CreateSupplierRequest request, SupplierService suppliers, CancellationToken ct) =>
{
    try { var supplier = await suppliers.CreateAsync(request, ct); return Results.Created($"/api/v1/suppliers/{supplier.Id}", supplier); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplier"] = [ex.Message] }); }
}).RequireAuthorization("PurchasingWrite");
api.MapPut("/suppliers/{id:guid}", async (Guid id, UpdateSupplierRequest request, SupplierService suppliers, CancellationToken ct) =>
{
    try { return Results.Ok(await suppliers.UpdateAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplier"] = [ex.Message] }); }
}).RequireAuthorization("PurchasingWrite");
api.MapPut("/suppliers/{id:guid}/status", async (Guid id, SetSupplierActiveRequest request, SupplierService suppliers, CancellationToken ct) =>
{
    try { return Results.Ok(await suppliers.SetActiveAsync(id, request, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplier"] = [ex.Message] }); }
}).RequireAuthorization("PurchasingWrite");
api.MapDelete("/suppliers/{id:guid}", async (Guid id, long expectedRevision, SupplierService suppliers, CancellationToken ct) =>
{
    try { return Results.Ok(await suppliers.DeactivateAsync(id, expectedRevision, ct)); }
    catch (ConcurrencyConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["supplier"] = [ex.Message] }); }
}).RequireAuthorization("PurchasingWrite");
api.MapGet("/purchases", async (string? search, PurchaseStatus? status, int? page, int? pageSize, StoreService store, CancellationToken ct) =>
    Results.Ok(await store.GetPurchaseOrdersPageAsync(search, status, page ?? 1, pageSize ?? 25, ct))).RequireAuthorization("PurchasingWrite");
api.MapPost("/purchases", async (CreatePurchaseOrderRequest request, StoreService store, CancellationToken ct) =>
{
    try { var purchase = await store.CreatePurchaseOrderAsync(request, ct); return Results.Created($"/api/v1/purchases/{purchase.Id}", purchase); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["purchase"] = [ex.Message] }); }
}).RequireAuthorization("PurchasingWrite");
api.MapPost("/purchases/{id:guid}/receive", async (Guid id, ReceivePurchaseOrderRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.ReceivePurchaseOrderAsync(id, CurrentActorId(user), request, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["receipt"] = [ex.Message] }); }
}).RequireAuthorization("PurchasingWrite");
api.MapPost("/purchases/{id:guid}/payments", async (Guid id, CreateSupplierPaymentRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    try { var order = await store.RecordSupplierPaymentAsync(id, CurrentActorId(user), request, ct); return Results.Ok(order); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["payment"] = [ex.Message] }); }
}).RequireAuthorization("SupplierPayments");
api.MapPost("/purchases/{id:guid}/cancel", async (Guid id, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.CancelPurchaseOrderAsync(id, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["purchase"] = [ex.Message] }); }
}).RequireAuthorization("PurchasingWrite");

api.MapGet("/cash/session", async (string? registerCode, StoreService store, CancellationToken ct) => Results.Ok(await store.GetCurrentCashSessionAsync(registerCode ?? "MAIN", ct)))
    .RequireAuthorization("CashManagement");
api.MapGet("/cash/sessions", async (int? limit, StoreService store, CancellationToken ct) => Results.Ok(await store.GetRecentCashSessionsAsync(limit ?? 10, ct)))
    .RequireAuthorization("CashManagement");
api.MapPost("/cash/sessions", async (OpenCashSessionRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.OpenCashSessionAsync(CurrentActorId(user), request, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cashSession"] = [ex.Message] }); }
}).RequireAuthorization("CashManagement");
api.MapPost("/cash/sessions/{id:guid}/movements", async (Guid id, CashMovementRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.RecordCashMovementAsync(id, CurrentActorId(user), request, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["movement"] = [ex.Message] }); }
}).RequireAuthorization("CashManagement");
api.MapPost("/cash/sessions/{id:guid}/close", async (Guid id, CloseCashSessionRequest request, ClaimsPrincipal user, StoreService store, CancellationToken ct) =>
{
    try { return Results.Ok(await store.CloseCashSessionAsync(id, CurrentActorId(user), request, ct)); }
    catch (DomainException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["cashSession"] = [ex.Message] }); }
}).RequireAuthorization("CashManagement");
api.MapGet("/sales/{id:guid}/receipt", async (Guid id, StoreService store, AuditLogService audit, HttpContext context, CancellationToken ct) =>
{
    var receipt = await store.GetSaleReceiptAsync(id, ct);
    if (receipt is not null) await audit.RecordSaleReceiptReadAsync(new SaleReceiptReadRequest(id, context.TraceIdentifier), ct);
    return receipt is null ? Results.NotFound() : Results.Ok(receipt);
}).RequireAuthorization("SalesRead");

Guid CurrentActorId(ClaimsPrincipal principal) => Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;


    }
}
