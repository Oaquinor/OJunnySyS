using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Threading.RateLimiting;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Web.Identity;
using OJunnySyS.Web.Components;
using OJunnySyS.Web.Endpoints;
using OJunnySyS.Web.Presentation;
using OJunnySyS.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddInteractiveWebAssemblyComponents()
    .AddAuthenticationStateSerialization(options => options.SerializeAllClaims = true);
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddControllersWithViews();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("registration", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(15),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("authentication", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 15,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("pos-device-registration", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(15),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});
builder.Services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = true;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
    .AddEntityFrameworkStores<StoreDbContext>()
    .AddDefaultTokenProviders();
builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, TenantClaimsPrincipalFactory>();
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider, TenantSecurityStampRevalidatingAuthenticationStateProvider>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<OJunnySyS.Application.Abstractions.ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, TenantContextCircuitHandler>();
builder.Services.ConfigureApplicationCookie(options =>
{
    var validatePrincipal = options.Events.OnValidatePrincipal;
    options.LoginPath = "/account/login";
    options.AccessDeniedPath = "/account/denied";
    options.Cookie.Name = "OJunnySyS.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api")) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api")) { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnValidatePrincipal = async context =>
    {
        if (validatePrincipal is not null) await validatePrincipal(context);
        if (context.Principal?.Identity?.IsAuthenticated != true) return;
        if (context.Principal.HasClaim(claim => claim.Type == "tenant_id") &&
            context.Principal.HasClaim(claim => claim.Type == TenantPermissions.ClaimType)) return;
        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.GetUserAsync(context.Principal);
        if (user?.TenantId is null) return;
        var claimsFactory = context.HttpContext.RequestServices.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        context.ReplacePrincipal(await claimsFactory.CreateAsync(user));
        context.ShouldRenew = true;
    };
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("CatalogWrite", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ProductsManage));
    options.AddPolicy("CrmWrite", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.CrmManage));
    options.AddPolicy("ReportsRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReportsRead));
    options.AddPolicy("DashboardRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReportsRead, TenantPermissions.SalesRead));
    options.AddPolicy("PayablesRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReportsRead, TenantPermissions.PurchasesManage));
    options.AddPolicy("SalesRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesRead));
    options.AddPolicy("SalesQuoteManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesQuotesManage));
    options.AddPolicy("ReceivablesRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReceivablesManage));
    options.AddPolicy("CustomerStatementRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReceivablesManage, TenantPermissions.CustomersManage));
    options.AddPolicy("Checkout", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PosUse));
    options.AddPolicy("SalesReturn", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesReturn));
    options.AddPolicy("PurchasingWrite", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PurchasesManage));
    options.AddPolicy("PurchasingApprove", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PurchasesApprove));
    options.AddPolicy("PurchaseRequestsAccess", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PurchasesManage, TenantPermissions.PurchasesApprove));
    options.AddPolicy("SupplierPayments", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PurchasesPay));
    options.AddPolicy("CashManagement", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PosUse));
    options.AddPolicy("TenantUserManagement", policy => policy.RequireRole(AppRoles.Administrator));
    options.AddPolicy("CrmManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.CrmSegmentsManage));
    options.AddPolicy("CustomerManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.CustomersManage));
    options.AddPolicy("InventoryManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.InventoryManage));
    options.AddPolicy("PosAccess", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PosUse));
    options.AddPolicy("PosConfigure", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PosConfigure));
    options.AddPolicy("SalesQuoteAccess", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesQuotesManage));
    options.AddPolicy("AccountingManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.AccountingManage));
    options.AddPolicy("BankingManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.BankingManage));
    options.AddPolicy("CompanyManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.CompanyManage));
    options.AddPolicy("PaymentMethodsManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PaymentMethodsManage));
    options.AddPolicy("AuditRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.AuditRead));
});
builder.Services.AddProblemDetails();

var connectionString = builder.Configuration.GetConnectionString("OjunnySyS")
    ?? throw new InvalidOperationException("Configure la conexión MySQL con ConnectionStrings__OjunnySyS.");
var businessTimeZone = builder.Configuration["BusinessTimeZone"] ?? "America/Santo_Domingo";
builder.Services.AddInfrastructure(connectionString, businessTimeZone);
builder.Services.AddScoped<StoreService>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddScoped<AccountSecurityAuditor>();
builder.Services.AddScoped<PosOfflineDeviceService>();
builder.Services.AddScoped<ParkedSaleService>();
builder.Services.AddScoped<SalesQuoteService>();
builder.Services.AddScoped<PurchaseRequestService>();
builder.Services.AddScoped<SupplierInvoiceService>();
builder.Services.AddScoped<SupplierCreditNoteService>();
builder.Services.AddScoped<SupplierAdvanceService>();
builder.Services.AddScoped<CrmService>();
builder.Services.AddScoped<PlatformManagementService>();
builder.Services.AddScoped<TenantSettingsService>();
builder.Services.AddScoped<TenantWorkspaceService>();
builder.Services.AddScoped<TenantUserService>();
builder.Services.AddScoped<TenantRoleService>();
builder.Services.AddScoped<CustomerTagService>();
builder.Services.AddScoped<CustomerSegmentService>();
builder.Services.AddScoped<PosRegisterService>();
builder.Services.AddScoped<WarehouseService>();
builder.Services.AddScoped<PosPaymentMethodService>();
builder.Services.AddScoped<TaxProfileService>();
builder.Services.AddScoped<ProductCategoryService>();
builder.Services.AddScoped<AccountingService>();
builder.Services.AddScoped<BankingService>();
builder.Services.AddScoped<ReportTemplateService>();
builder.Services.AddScoped<ProductImageStorage>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));
app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    context.RequestServices.GetRequiredService<TenantContext>().SetFromPrincipal(context.User);
    await next();
});
app.UseMiddleware<TenantAccessMiddleware>();
app.UseAntiforgery();

app.MapOJunnySySEndpoints();

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
    await DatabaseInitializer.InitializeAsync(app.Services);
await IdentityInitializer.InitializeAsync(app.Services, app.Configuration);

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(OJunnySyS.PosClient.Pages.PosClientPage).Assembly);

app.Run();

public sealed record CreateCustomerRequest(string FirstName, string LastName, string Email, string Phone, string? Company);
public sealed record CreateProductRequest(string Sku, string Name, string Category, decimal UnitPrice, int StockOnHand, string? Barcode, decimal? TaxRateOverride = null, decimal? InitialUnitCost = null, Guid? TaxProfileId = null, string? ImageUrl = null, Guid? InitialWarehouseId = null, Guid? ProductCategoryId = null);
