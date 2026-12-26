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
        CollectionAssert.AreEqual(new[] { "/app/pos", "/app/restaurant", "/app/cash" },
            modules[0].Module.GetVisibleItems(user).Select(x => x.Href).ToArray());
        Assert.IsFalse(modules[0].Module.GetVisibleItems(user).Any(x =>
            x.Href is "/app/restaurant/recipes" or "/app/pos/registers"));
        Assert.IsFalse(modules[0].Module.GetVisibleItems(user).Any(x =>
            x.Href is "/app/restaurant/recipes" or "/app/pos/registers"));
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

    [TestMethod]
    public void Sidebar_keeps_all_allowed_links_and_marks_only_the_most_specific_route()
    {
        var user = Principal(TenantPermissions.SalesRead, TenantPermissions.CustomersManage,
            TenantPermissions.ProductsManage, TenantPermissions.InventoryManage);

        var menu = ModuleNavigationCatalog.GetSidebarSections(user, "management", "/app/products/prices/campaigns");
        var expected = ModuleNavigationCatalog.GetVisibleItems(user, "management").Select(item => item.Href).ToArray();
        var actual = menu.SelectMany(section => section.Items).Select(item => item.Href).ToArray();

        CollectionAssert.AreEquivalent(expected, actual);
        Assert.HasCount(actual.Length, actual.Distinct());
        CollectionAssert.AreEqual(new[] { "Inicio", "Clientes y CRM", "Productos e inventario" },
            menu.Select(section => section.Label).ToArray());
        Assert.AreEqual("/app/products/prices", menu.Single(section => section.ActiveHref is not null).ActiveHref);
        Assert.IsFalse(actual.Contains("/app/users"));
    }

    [TestMethod]
    public void Cashier_with_two_allowed_entries_gets_direct_links_without_advanced_groups()
    {
        var user = Principal(TenantPermissions.PosUse);
        var sidebar = ModuleNavigationCatalog.GetSidebarSections(user, "sales", "/app/cash");

        var section = sidebar.Single();
        Assert.AreEqual(string.Empty, section.Label);
        Assert.AreEqual("/app/cash", section.ActiveHref);
        CollectionAssert.AreEqual(new[] { "/app/pos", "/app/restaurant", "/app/cash" },
            section.Items.Select(item => item.Href).ToArray());
        Assert.IsEmpty(ModuleNavigationCatalog.GetSidebarSections(user, "management", "/app"));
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
