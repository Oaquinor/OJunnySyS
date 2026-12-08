using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Web.Navigation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class ModuleNavigationCatalogTests
{
    [TestMethod]
    public void Pos_user_sees_only_the_sales_module_and_enters_pos()
    {
        var user = Principal(TenantPermissions.PosUse);

        var modules = ModuleNavigationCatalog.GetVisibleModules(user);

        CollectionAssert.AreEqual(new[] { "sales" }, modules.Select(x => x.Module.Key).ToArray());
        Assert.AreEqual("/app/pos", modules[0].EntryPath);
        CollectionAssert.AreEqual(new[] { "/app/pos", "/app/cash" },
            modules[0].Module.GetVisibleItems(user).Select(x => x.Href).ToArray());
    }

    [TestMethod]
    public void Partial_permissions_route_to_first_page_the_user_can_open()
    {
        var user = Principal(TenantPermissions.CustomersManage, TenantPermissions.AuditRead);

        var modules = ModuleNavigationCatalog.GetVisibleModules(user);

        CollectionAssert.AreEqual(new[] { "management", "reports" }, modules.Select(x => x.Module.Key).ToArray());
        Assert.AreEqual("/app/customers", modules[0].EntryPath);
        Assert.AreEqual("/app/audit", modules[1].EntryPath);
        Assert.AreEqual("reports", ModuleNavigationCatalog.GetModuleForPath("/app/audit")?.Key);
        Assert.AreEqual("sales", ModuleNavigationCatalog.GetModuleForPath("/app/receipts/123")?.Key);
    }

    [TestMethod]
    public void Platform_administration_is_independent_from_tenant_modules()
    {
        var user = Principal([], [new Claim(ClaimTypes.Role, "PlatformAdministrator")]);

        var modules = ModuleNavigationCatalog.GetVisibleModules(user);

        CollectionAssert.AreEqual(new[] { "platform" }, modules.Select(x => x.Module.Key).ToArray());
        Assert.AreEqual("/platform/tenants", modules[0].EntryPath);
    }

    [TestMethod]
    public async Task Invoice_permission_opens_only_invoicing_and_does_not_grant_pos_checkout()
    {
        var user = Principal(TenantPermissions.SalesInvoicesManage);
        var module = ModuleNavigationCatalog.GetVisibleModules(user).Single();
        Assert.AreEqual("/app/sales/invoices/new", module.EntryPath);
        CollectionAssert.AreEqual(new[] { "/app/sales/invoices/new" }, module.Module.GetVisibleItems(user).Select(x => x.Href).ToArray());
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.LoggingServiceCollectionExtensions.AddLogging(services);
        OJunnySyS.Web.DependencyInjection.WebServiceCollectionExtensions.AddOJunnySySAuthorization(services);
        using var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        var authorization = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>(provider);
        Assert.IsTrue((await authorization.AuthorizeAsync(user, null, "SalesInvoiceManage")).Succeeded);
        Assert.IsFalse((await authorization.AuthorizeAsync(user, null, "Checkout")).Succeeded);
        Assert.IsFalse((await authorization.AuthorizeAsync(Principal(TenantPermissions.PosUse), null, "SalesInvoiceManage")).Succeeded);
    }

    private static ClaimsPrincipal Principal(params string[] permissions) => Principal(permissions, []);

    private static ClaimsPrincipal Principal(string[] permissions, IEnumerable<Claim> extraClaims)
    {
        var claims = permissions.Select(permission => new Claim(TenantPermissions.ClaimType, permission))
            .Concat(extraClaims)
            .ToArray();
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test", ClaimTypes.Name, ClaimTypes.Role));
    }
}
