using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Web.Components;
using OJunnySyS.Web.Identity;
using OJunnySyS.Web.Services;

namespace OJunnySyS.Web.DependencyInjection;

public static class WebServiceCollectionExtensions
{
    public static IServiceCollection AddOJunnySySPresentation(this IServiceCollection services)
    {
        services.AddHttpClient<IDgiiElectronicInvoicingGateway, DgiiElectronicInvoicingGateway>(client =>
            client.Timeout = TimeSpan.FromSeconds(30));
        services.AddRazorComponents().AddInteractiveServerComponents().AddInteractiveWebAssemblyComponents()
            .AddAuthenticationStateSerialization(options => options.SerializeAllClaims = true);
        services.AddCascadingAuthenticationState();
        services.AddControllersWithViews();
        services.AddProblemDetails();
        return services;
    }

    public static IServiceCollection AddOJunnySySRateLimiting(this IServiceCollection services, IConfiguration configuration, bool development = false)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("registration", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = development ? configuration.GetValue("RateLimiting:Registration:PermitLimit", 5) : 5,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
            options.AddPolicy("authentication", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = configuration.GetValue("RateLimiting:Authentication:PermitLimit", 15),
                    Window = TimeSpan.FromMinutes(configuration.GetValue("RateLimiting:Authentication:WindowMinutes", 5)),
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
        return services;
    }

    public static IServiceCollection AddOJunnySySIdentity(this IServiceCollection services, IWebHostEnvironment environment)
    {
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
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
        services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ReadAccessHandler>();
        services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, TenantClaimsPrincipalFactory>();
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));
        services.AddScoped<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider, TenantSecurityStampRevalidatingAuthenticationStateProvider>();
        services.AddHttpContextAccessor();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, TenantContextCircuitHandler>();
        services.ConfigureApplicationCookie(options =>
        {
            var validatePrincipal = options.Events.OnValidatePrincipal;
            options.LoginPath = "/account/login";
            options.AccessDeniedPath = "/account/denied";
            options.Cookie.Name = "OJunnySyS.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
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
        return services;
    }

    public static IServiceCollection AddOJunnySySAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy("CatalogWrite", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ProductsManage));
            options.AddPolicy("PayrollManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PayrollManage));
            options.AddPolicy("RecruitmentRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.RecruitmentRead));
            options.AddPolicy("CrmWrite", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.CrmManage));
            options.AddPolicy("ReportsRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReportsRead));
            options.AddPolicy("DashboardRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReportsRead, TenantPermissions.SalesRead));
            options.AddPolicy("PayablesRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ReportsRead, TenantPermissions.PurchasesManage));
            options.AddPolicy("InvoiceDocumentRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesRead, TenantPermissions.SalesInvoicesManage));
            options.AddPolicy("SalesInvoiceManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesInvoicesManage));
            options.AddPolicy("SalesRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesRead));
            options.AddPolicy("SalesQuoteManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.SalesQuotesManage));
            options.AddPolicy("ReceivablesView", policy => policy.AddRequirements(new CurrentReadAccess(TenantPermissions.ReceivablesView)));
            options.AddPolicy("ReceivablesRead", policy => policy.AddRequirements(new CurrentReadAccess(TenantPermissions.ReceivablesManage)));
            options.AddPolicy("ReceivablesCollect", policy => policy.AddRequirements(new CurrentReadAccess(TenantPermissions.ReceivablesCollect)));
            options.AddPolicy("ReceivablesHistory", policy => policy.AddRequirements(new CurrentReadAccess(TenantPermissions.ReceivablesHistory)));
            options.AddPolicy("ReceivablesReverse", policy => policy.AddRequirements(
                new CurrentReadAccess(TenantPermissions.ReceivablesHistory), new CurrentReadAccess(TenantPermissions.ReceiptReverse)));
            options.AddPolicy("CustomerStatementRead", policy => policy.AddRequirements(new CurrentReadAccess(TenantPermissions.ReceivablesView, statement: true)));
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
            options.AddPolicy("PropertyManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PropertyManage));
            options.AddPolicy("TrainingManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.TrainingManage));
            options.AddPolicy("WorkshopManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.WorkshopManage));
            options.AddPolicy("AccountingManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.AccountingManage));
            options.AddPolicy("ExpensesWrite", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ExpensesManage));
            options.AddPolicy("ExpensesApprove", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.ExpensesApprove));
            options.AddPolicy("ExpensesAccess", policy => policy.RequireAssertion(context =>
                context.User.HasClaim(TenantPermissions.ClaimType, TenantPermissions.ExpensesManage)
                || context.User.HasClaim(TenantPermissions.ClaimType, TenantPermissions.ExpensesApprove)));
            options.AddPolicy("CooperativeRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.CooperativeRead));
            options.AddPolicy("BankingManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.BankingManage));
            options.AddPolicy("CompanyManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.CompanyManage));
            options.AddPolicy("PaymentMethodsManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.PaymentMethodsManage));
            options.AddPolicy("AuditRead", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.AuditRead)
                .AddRequirements(new CurrentReadAccess(TenantPermissions.AuditRead)));
            options.AddPolicy("DocumentRetentionManage", policy => policy.RequireClaim(TenantPermissions.ClaimType, TenantPermissions.DocumentRetentionManage));
        });
        return services;
    }

    public static IServiceCollection AddOJunnySySApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<StoreService>();
        services.AddScoped<SalesInvoiceService>();
        services.AddScoped<ProductCatalogService>();
        services.AddScoped<PriceListService>();
        services.AddScoped<InventoryOperationsService>();
        services.AddScoped<ReceivablesService>();
        services.AddScoped<PayablesService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<CustomFieldService>();
        services.AddScoped<SupplierService>();
        services.AddScoped<AuditLogService>();
        services.AddScoped<AttachmentRetentionService>();
        services.AddScoped<AccountSecurityAuditor>();
        services.AddScoped<PosOfflineDeviceService>();
        services.AddScoped<ParkedSaleService>();
        services.AddScoped<SalesQuoteService>();
        services.AddScoped<PurchaseRequestService>();
        services.AddScoped<SupplierInvoiceService>();
        services.AddScoped<SupplierCreditNoteService>();
        services.AddScoped<SupplierAdvanceService>();
        services.AddScoped<CustomerAdvanceService>();
        services.AddScoped<CrmService>();
        services.AddScoped<PlatformManagementService>();
        services.AddScoped<TenantSubscriptionBillingService>();
        services.AddScoped<PlatformAuditService>();
        services.AddHostedService<SubscriptionRenewalWorker>();
        services.AddScoped<TenantSettingsService>();
        services.AddScoped<NcfSequenceService>();
        services.AddScoped<ElectronicFiscalProfileService>();
        services.AddScoped<DgiiIncomingFiscalReceptionService>();
        services.AddScoped<DgiiIncomingFiscalDocumentService>();
        services.AddScoped<ElectronicFiscalSequenceService>();
        services.AddScoped<ElectronicFiscalDocumentService>();
        services.AddScoped<ElectronicFiscalCertificationService>();
        services.AddScoped<ReportFavoriteService>();
        services.AddScoped<DashboardWidgetPreferenceService>();
        services.AddScoped<ExpenseService>();
        services.AddScoped<ExpenseApprovalService>();
        services.AddScoped<RecurringExpenseService>();
        services.AddScoped<TenantWorkspaceService>();
        services.AddScoped<TenantUserService>();
        services.AddScoped<TenantRoleService>();
        services.AddScoped<CustomerTagService>();
        services.AddScoped<CustomerSegmentService>();
        services.AddScoped<PosRegisterService>();
        services.AddScoped<CostCenterService>();
        services.AddScoped<WarehouseService>();
        services.AddScoped<PosPaymentMethodService>();
        services.AddScoped<TaxProfileService>();
        services.AddScoped<ProductCategoryService>();
        services.AddScoped<AccountingService>();
        services.AddScoped<BudgetService>();
        services.AddScoped<FixedAssetService>();
        services.AddScoped<CooperativeService>();
        services.AddScoped<AccountingPeriodService>();
        services.AddScoped<BankingService>();
        services.AddScoped<ReportTemplateService>();
        services.AddScoped<ProductImageStorage>();
        return services;
    }
}
