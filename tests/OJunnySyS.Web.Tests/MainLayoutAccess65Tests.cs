using System.Net;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Web.Components.Layout;
using OJunnySyS.Web.Identity;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class MainLayoutAccess65Tests
{
    private const string PlatformRole = "PlatformAdministrator";
    private const string Destination = "/platform/tenants";
    private const string Label = "Abrir administración de empresas";

    [TestMethod]
    public async Task A0053_DirectAppRequestRedirectsBeforeRendering()
    {
        var context = new DefaultHttpContext { User = Principal(PlatformRole) };
        context.Request.Path = "/app";
        var scope = new TenantContext();
        scope.SetFromPrincipal(context.User);
        var reachedEndpoint = false;
        var middleware = new TenantAccessMiddleware(_ => { reachedEndpoint = true; return Task.CompletedTask; });

        await middleware.InvokeAsync(context, scope, DispatchProxy.Create<ITenantAccessGuard, NoCalls>());

        Assert.IsFalse(reachedEndpoint);
        Assert.IsNull(scope.CurrentTenantId);
        Assert.AreEqual(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.AreEqual(Destination, context.Response.Headers.Location.ToString());
    }

    [TestMethod]
    public async Task A0053_LayoutWithoutTenantShowsPlatformLinkOnlyToPlatformRole()
    {
        var admin = await Content(PlatformRole);
        StringAssert.Contains(admin, "Selecciona una empresa");
        StringAssert.Contains(admin, Label);
        var link = admin[..admin.IndexOf(Label, StringComparison.Ordinal)];
        var anchor = link[link.LastIndexOf("<a ", StringComparison.Ordinal)..];
        StringAssert.Contains(anchor, "href=\"" + Destination + "\"");
        Assert.IsFalse(admin.Contains("Ver detalles de acceso", StringComparison.Ordinal));

        var member = await Content("Administrator");
        StringAssert.Contains(member, "Tu cuenta no tiene una empresa activa");
        StringAssert.Contains(member, "href=\"/account/tenant-unavailable\"");
        Assert.IsFalse(member.Contains(Label, StringComparison.Ordinal));
    }

    private static ClaimsPrincipal Principal(string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "RenderTest"));

    private static async Task<string> Content(string role)
    {
        var scope = new TenantContext();
        var registrations = new ServiceCollection();
        registrations.AddLogging();
        registrations.AddAuthorizationCore();
        registrations.AddSingleton<AuthenticationStateProvider>(new State(Principal(role)));
        registrations.AddCascadingAuthenticationState();
        registrations.AddSingleton<NavigationManager>(new Navigation());
        registrations.AddSingleton<AntiforgeryStateProvider>(new NoFormPost());
        registrations.AddSingleton(scope);
        registrations.AddSingleton(new TenantSettingsService(
            DispatchProxy.Create<ITenantSettingsRepository, NoCalls>(),
            DispatchProxy.Create<IElectronicFiscalLocationCatalog, NoCalls>()));
        await using var services = registrations.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(LayoutComponentBase.Body)] = (RenderFragment)(builder => builder.AddContent(0, "CUERPO_PRIVADO_65"))
            });
            return (await renderer.RenderComponentAsync<MainLayout>(parameters)).ToHtmlString();
        });
        Assert.IsNull(scope.CurrentTenantId);
        Assert.IsFalse(html.Contains("CUERPO_PRIVADO_65", StringComparison.Ordinal));
        var content = html[html.IndexOf("id=\"workspace-body\"", StringComparison.Ordinal)..];
        return WebUtility.HtmlDecode(content);
    }

    private sealed class Navigation : NavigationManager
    {
        public Navigation() => Initialize("https://example.test/", "https://example.test/app");
    }

    private sealed class State(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(principal));
    }

    private sealed class NoFormPost : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => null;
    }

    public class NoCalls : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException("No corresponde consultar datos de empresa sin empresa seleccionada.");
    }
}
