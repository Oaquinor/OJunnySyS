using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Web.Controllers;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class CardNetCheckoutPageTests
{
    private const string Path = "/app/workspace/billing/cardnet/checkout";
    private const string LocalBase = "https://127.0.0.1";
    private const string LocalAction = LocalBase + "/test-only/not-submitted";

    [TestMethod]
    public async Task P094_Renders_actual_checkout_after_role_antiforgery_and_invoice_checks_in_memory()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = [],
            EnvironmentName = "Testing",
            ApplicationName = typeof(WorkspaceBillingController).Assembly.GetName().Name
        });
        builder.Logging.ClearProviders();
        builder.Configuration["CardNet:PublicBaseUrl"] = LocalBase;
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddRazorComponents();
        builder.Services.AddControllersWithViews();
        builder.Services.AddAuthentication("Local").AddScheme<AuthenticationSchemeOptions, LocalIdentity>("Local", _ => { });
        builder.Services.AddAuthorization();
        var ports = new LocalCheckout();
        var billing = DispatchProxy.Create<ISubscriptionBillingRepository, StrictRepository>();
        var repository = (StrictRepository)billing;
        repository.Fixture = ports;
        builder.Services.AddSingleton<ITenantContext>(ports);
        builder.Services.AddSingleton<ICardNetHostedCheckoutGateway>(ports);
        builder.Services.AddSingleton<ISecretProtector>(ports);
        builder.Services.AddSingleton(billing);
        builder.Services.AddSingleton(DispatchProxy.Create<IAuditLogRepository, StrictRepository>());
        builder.Services.AddScoped<TenantSubscriptionBillingService>();
        builder.Services.AddScoped<AuditLogService>();

        // Use the application services without starting Kestrel, the ERP, or background services.
        await using var host = builder.Build();
        var pipeline = new ApplicationBuilder(host.Services);
        pipeline.UseRouting();
        pipeline.UseAuthentication();
        pipeline.UseAuthorization();
        pipeline.UseEndpoints(endpoints => endpoints.MapControllers());
        var dispatch = pipeline.Build();

        async Task<(int Status, string Html, string Redirect)> Send(string? role, bool includeToken, Guid invoice)
        {
            await using var scope = host.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var principal = role is null ? new ClaimsPrincipal(new ClaimsIdentity()) :
                new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, ports.User.ToString()),
                    new Claim(ClaimTypes.Role, role)
                }, "Local"));
            var http = new DefaultHttpContext { RequestServices = services, User = principal };
            http.Request.Method = HttpMethods.Post;
            http.Request.Scheme = "https";
            http.Request.Host = new HostString("127.0.0.1");
            http.Request.Path = Path;
            var form = new Dictionary<string, string> { ["invoiceId"] = invoice.ToString() };
            if (includeToken)
            {
                // Use the framework's own antiforgery pair, only inside this in-memory request.
                var issuer = new DefaultHttpContext { RequestServices = services, User = principal };
                issuer.Request.Scheme = "https";
                issuer.Request.Host = http.Request.Host;
                var pair = services.GetRequiredService<IAntiforgery>().GetTokens(issuer);
                var cookie = services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie.Name;
                http.Request.Headers.Cookie = $"{cookie}={pair.CookieToken}";
                form[pair.FormFieldName] = pair.RequestToken!;
            }
            using var content = new FormUrlEncodedContent(form);
            var bytes = await content.ReadAsByteArrayAsync();
            http.Request.ContentType = "application/x-www-form-urlencoded";
            http.Request.ContentLength = bytes.Length;
            using var requestBody = new MemoryStream(bytes);
            using var responseBody = new MemoryStream();
            http.Request.Body = requestBody;
            http.Response.Body = responseBody;
            await dispatch(http);
            await http.Response.CompleteAsync();
            return (http.Response.StatusCode, WebUtility.HtmlDecode(Encoding.UTF8.GetString(responseBody.ToArray())),
                http.Response.Headers.Location.ToString());
        }

        Assert.AreEqual(401, (await Send(null, false, ports.Invoice)).Status);
        Assert.AreEqual(403, (await Send("Cashier", true, ports.Invoice)).Status);
        Assert.AreEqual(400, (await Send("Administrator", false, ports.Invoice)).Status);
        Assert.AreEqual(0, repository.InvoiceReads);
        var unknown = await Send("Administrator", true, Guid.NewGuid());
        Assert.AreEqual(302, unknown.Status);
        Assert.AreEqual("/app/workspace/billing", unknown.Redirect);
        Assert.AreEqual(0, ports.Requests.Count);
        Assert.AreEqual(0, repository.Recorded);

        var result = await Send("Administrator", true, ports.Invoice);
        Assert.AreEqual(200, result.Status);
        Assert.AreEqual(1, repository.Recorded);
        Assert.AreEqual(1, ports.Requests.Count);
        var request = ports.Requests.Single();
        Assert.AreEqual(125050L, request.AmountMinorUnits);
        Assert.AreEqual("DOP", request.CurrencyCode);
        Assert.AreEqual(new Uri(LocalBase + "/app/workspace/billing/cardnet/return"), request.ReturnUrl);
        Assert.AreEqual(request.ReturnUrl, request.CancelUrl);
        StringAssert.Contains(result.Html, "Continuar a CardNET");
        StringAssert.Contains(result.Html, ">Factura</dt>");
        StringAssert.Contains(result.Html, ">ENSAYO-094</dd>");
        StringAssert.Contains(result.Html, ">Total a pagar</dt>");
        StringAssert.Contains(result.Html, ">DOP " + 1250.50m.ToString("N2") + "</dd>");
        StringAssert.Contains(result.Html, "data-oj-icon=\"checkout\"");
        StringAssert.Contains(result.Html, "data-oj-icon=\"arrow-left\"");
        StringAssert.Contains(result.Html, "name=\"referrer\" content=\"no-referrer\"");
        StringAssert.Contains(result.Html, $"method=\"post\" action=\"{LocalAction}\"");
        StringAssert.Contains(result.Html, "type=\"hidden\" name=\"SESSION\" value=\"local-session\"");
        StringAssert.Contains(result.Html, "Continuar al pago seguro");
        StringAssert.Contains(result.Html, "href=\"/app/workspace/billing\"");
        StringAssert.Contains(result.Html, "Cancelar y volver");
        Assert.IsFalse(result.Html.Contains("local-private-marker", StringComparison.Ordinal));
        Assert.IsFalse(result.Html.Contains("local-protected-marker", StringComparison.Ordinal));
    }

    private sealed class LocalIdentity(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            Context.User.Identity?.IsAuthenticated == true
                ? AuthenticateResult.Success(new AuthenticationTicket(Context.User, Scheme.Name))
                : AuthenticateResult.NoResult());
    }

    public sealed class LocalCheckout : ITenantContext, ICardNetHostedCheckoutGateway, ISecretProtector
    {
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid User { get; } = Guid.NewGuid();
        public Guid Invoice { get; } = Guid.NewGuid();
        public Guid? CurrentTenantId => Tenant;
        public Guid? CurrentUserId => User;
        public Guid GetRequiredTenantId() => Tenant;
        public void SetTenantId(Guid? tenantId) => throw new NotSupportedException();
        public bool IsEnabled => true;
        public List<CardNetHostedSessionRequest> Requests { get; } = [];
        public Task<CardNetHostedSession> CreateSessionAsync(CardNetHostedSessionRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(new CardNetHostedSession("local-session", "local-private-marker"));
        }
        public Uri GetAuthorizationUri() => new(LocalAction);
        public Task<CardNetHostedTransactionResult> GetTransactionResultAsync(string sessionId, string sessionKey,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public string Protect(Guid tenantId, string plaintext) =>
            tenantId == Tenant && plaintext == "local-private-marker" ? "local-protected-marker" : throw new InvalidOperationException();
        public string Unprotect(Guid tenantId, string protectedValue) => throw new NotSupportedException();
    }

    // Only these two repository methods exist in the fixture. Confirming, submitting or
    // verifying a payment and all other application writes are deliberately unsupported.
    public class StrictRepository : DispatchProxy
    {
        public LocalCheckout Fixture { get; set; } = null!;
        public int InvoiceReads { get; private set; }
        public int Recorded { get; private set; }
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(ISubscriptionBillingRepository.GetCardNetInvoiceAsync))
            {
                InvoiceReads++;
                var visible = Equals(args![0], Fixture.Tenant) && Equals(args[1], Fixture.Invoice);
                return Task.FromResult<CardNetInvoiceForCheckout?>(visible
                    ? new(Fixture.Invoice, "ENSAYO-094", 1250.50m, "DOP", SubscriptionInvoiceStatus.Open) : null);
            }
            if (targetMethod?.Name == nameof(ISubscriptionBillingRepository.RecordCardNetCheckoutAsync))
            {
                if (!Equals(args![0], Fixture.Tenant) || !Equals(args[1], Fixture.User) || !Equals(args[2], Fixture.Invoice)
                    || !Equals(args[3], "local-session") || !Equals(args[4], "local-protected-marker"))
                    throw new InvalidOperationException();
                Recorded++;
                return Task.FromResult(new SubscriptionPaymentSummary(Guid.NewGuid(), Fixture.Tenant, "Ensayo",
                    "ENSAYO-094", SubscriptionPaymentMethod.Cardnet, 1250.50m, "DOP", "local-session",
                    SubscriptionPaymentStatus.AwaitingReview, DateTimeOffset.UnixEpoch, null, null, null));
            }
            throw new NotSupportedException(targetMethod?.Name);
        }
    }
}
