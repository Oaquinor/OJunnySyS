using System.Security.Claims;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Navigation;

public sealed record NavigationItemDefinition(
    string Href,
    string Label,
    string Icon,
    IReadOnlyList<string> AnyPermissions,
    IReadOnlyList<string>? AnyRoles = null,
    bool MatchExact = false,
    string SidebarSection = "");

public sealed record NavigationSidebarSection(
    string Label,
    IReadOnlyList<NavigationItemDefinition> Items,
    string? ActiveHref);

public sealed record NavigationModuleDefinition(
    string Key,
    string Label,
    string Description,
    string Icon,
    string CardClass,
    string IconClass,
    IReadOnlyList<NavigationItemDefinition> Items,
    bool External = false)
{
    public IReadOnlyList<NavigationItemDefinition> GetVisibleItems(ClaimsPrincipal user) =>
        Items.Where(item => IsAuthorized(user, item)).ToArray();

    public string? GetEntryPath(ClaimsPrincipal user) => GetVisibleItems(user).FirstOrDefault()?.Href;

    private static bool IsAuthorized(ClaimsPrincipal user, NavigationItemDefinition item)
    {
        if (item.Href is "/app/receivables" or "/app/reports/customer-statement" &&
            Guid.TryParse(user.FindFirstValue("tenant_id"), out var tenant))
        {
            var type = TenantPermissionQueries.OverrideType(tenant, TenantPermissions.ReceivablesView);
            var access = TenantPermissionQueries.ResolveOverride(user.FindAll(type).Select(c => c.Value));
            if (access != IndividualAccess.Inherit) return access == IndividualAccess.Grant;
        }
        var hasRole = item.AnyRoles is { Count: > 0 } roles && roles.Any(user.IsInRole);
        return hasRole || item.AnyPermissions.Any(permission =>
            user.HasClaim(TenantPermissions.ClaimType, permission));
    }
}

/// <summary>Single source of truth for module cards, sidebar entries, and permission-aware entry routes.</summary>
public static class ModuleNavigationCatalog
{
    private static readonly string[] Administrator = ["Administrator"];
    private static readonly string[] PlatformAdministrator = ["PlatformAdministrator"];
    private static readonly string[] None = [];
    private static readonly IReadOnlyDictionary<string, string[]> RouteAliases = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["sales"] = ["/app/receipts"],
        ["accounting"] = ["/app/supplier-advances"]
    };

    public static IReadOnlyList<NavigationModuleDefinition> All { get; } =
    [
        new("hr", "Recursos humanos", "Vacantes, candidaturas y contratación", "people",
            "hover:border-brand-500 hover:bg-brand-50/40", "bg-brand-50 text-brand-600",
            [Item("/app/hr/recruitment", "Reclutamiento", "people", [TenantPermissions.RecruitmentRead], section: "Selección"),
             Item("/app/hr/payroll", "Nómina", "money", [TenantPermissions.PayrollManage], section: "Personal")]),
        new("cooperative", "Cooperativa", "Afiliados, ahorro y solicitudes de préstamo", "bank",
            "hover:border-brand-500 hover:bg-brand-50/40", "bg-brand-50 text-brand-600",
            [Item("/app/cooperative", "Cooperativa", "bank", [TenantPermissions.CooperativeRead], section: "Afiliados y ahorro")]),
        new("management", "Gestión comercial", "CRM, clientes, productos y compras", "home",
            "hover:border-brand-500 hover:bg-brand-50/40", "bg-brand-50 text-brand-600",
            [
                Item("/app", "Resumen", "home", [TenantPermissions.ReportsRead, TenantPermissions.SalesRead], exact: true, section: "Inicio"),
                Item("/app/customers", "Clientes", "people", [TenantPermissions.CustomersManage], section: "Clientes y CRM"),
                Item("/app/properties", "Bienes raíces", "document", [TenantPermissions.PropertyManage], section: "Clientes y CRM"),
                Item("/app/training", "Escuela e instituto", "document", [TenantPermissions.TrainingManage], section: "Clientes y CRM"),
                Item("/app/workshop", "Taller", "document", [TenantPermissions.WorkshopManage], section: "Clientes y CRM"),
                Item("/app/products", "Productos", "catalog", [TenantPermissions.ProductsManage], section: "Productos e inventario"),
                Item("/app/products/prices", "Listas de precios", "price", [TenantPermissions.ProductsManage], section: "Productos e inventario"),
                Item("/app/crm", "Oportunidades y tareas", "trend", [TenantPermissions.CrmManage], section: "Clientes y CRM"),
                Item("/app/crm/segments", "Segmentos CRM", "target", [TenantPermissions.CrmSegmentsManage], section: "Clientes y CRM"),
                Item("/app/inventory/adjustments", "Ajustes de inventario", "inventory", [TenantPermissions.InventoryManage], section: "Productos e inventario"),
                Item("/app/inventory/production", "Producción", "inventory", [TenantPermissions.InventoryManage], section: "Productos e inventario"),
                Item("/app/inventory/warehouses", "Almacenes", "warehouse", [TenantPermissions.InventoryManage], section: "Productos e inventario"),
                Item("/app/suppliers", "Proveedores", "people", [TenantPermissions.PurchasesManage], section: "Compras"),
                Item("/app/purchase-invoices", "Facturas de proveedores", "document", [TenantPermissions.PurchasesManage], section: "Compras"),
                Item("/app/fiscal/incoming", "Buzón de e-CF", "document", [TenantPermissions.PurchasesManage], section: "Compras"),
                Item("/app/purchase-credit-notes", "Devoluciones y notas de crédito", "return", [TenantPermissions.PurchasesManage], section: "Compras"),
                Item("/app/purchases", "Órdenes de compra", "cart", [TenantPermissions.PurchasesManage], section: "Compras"),
                Item("/app/purchase-requests", "Solicitudes de compra", "cart", [TenantPermissions.PurchasesManage, TenantPermissions.PurchasesApprove], section: "Compras"),
                Item("/app/workspace", "Mi empresa", "company", None, Administrator, section: "Administración de empresa"),
                Item("/app/workspace/billing", "Plan y facturas", "document", None, Administrator, section: "Administración de empresa"),
                Item("/app/users", "Usuarios y accesos", "user", None, Administrator, section: "Administración de empresa"),
                Item("/app/settings", "Empresa e impuestos", "settings", [TenantPermissions.CompanyManage], section: "Administración de empresa"),
                Item("/app/settings/custom-fields", "Atributos personalizados", "settings", [TenantPermissions.CompanyManage], section: "Administración de empresa"),
                Item("/app/settings/electronic-invoicing", "Facturación electrónica", "document", [TenantPermissions.CompanyManage], section: "Administración de empresa"),
                Item("/app/settings/electronic-certification", "Certificación e-CF", "check", [TenantPermissions.CompanyManage], section: "Administración de empresa")
            ]),
        new("sales", "Ventas y caja", "POS, turnos, cobros y ventas", "pos",
            "hover:border-brand-500 hover:bg-emerald-50/40", "bg-emerald-50 text-emerald-700",
            [
                Item("/app/pos", "Punto de venta", "pos", [TenantPermissions.PosUse], section: "Caja y terminales"),
                Item("/app/restaurant", "Restaurante", "pos", [TenantPermissions.PosUse], section: "Caja y terminales"),
                Item("/app/restaurant/recipes", "Recetas", "pos", [TenantPermissions.PosConfigure], section: "Caja y terminales"),
                Item("/app/cash", "Caja y arqueo", "cash", [TenantPermissions.PosUse], section: "Caja y terminales"),
                Item("/app/pos/registers", "Terminales POS", "pos", [TenantPermissions.PosConfigure], section: "Caja y terminales"),
                Item("/app/settings/payments", "Medios de pago", "money", [TenantPermissions.PaymentMethodsManage], section: "Caja y terminales"),
                Item("/app/sales/invoices/new", "Facturación", "document", [TenantPermissions.SalesInvoicesManage], section: "Documentos de venta"),
                Item("/app/sales/quotes", "Cotizaciones", "quote", [TenantPermissions.SalesQuotesManage], section: "Documentos de venta"),
                Item("/app/sales", "Historial de ventas", "document", [TenantPermissions.SalesRead], section: "Documentos de venta"),
                Item("/app/receivables", "Cuentas por cobrar", "money", [TenantPermissions.ReceivablesManage, TenantPermissions.ReceivablesView], section: "Cobros y anticipos"),
                Item("/app/customer-advances", "Anticipos de clientes", "add", [TenantPermissions.ReceivablesManage], section: "Cobros y anticipos")
            ]),
        new("accounting", "Contabilidad", "Finanzas, bancos y gastos", "document",
            "hover:border-brand-500 hover:bg-sky-50/40", "bg-sky-50 text-sky-700",
            [
                Item("/app/accounting", "Contabilidad", "accounting", [TenantPermissions.AccountingManage], section: "Libros y cierres"),
                Item("/app/accounting/cost-centers", "Centros de costo", "cost-center", [TenantPermissions.AccountingManage], section: "Libros y cierres"),
                Item("/app/accounting/periods", "Cierres contables", "calendar", [TenantPermissions.AccountingManage], section: "Libros y cierres"),
                Item("/app/accounting/annual-close", "Cierre anual", "calendar", [TenantPermissions.AccountingManage], section: "Libros y cierres"),
                Item("/app/accounting/budgets", "Presupuestos", "accounting", [TenantPermissions.AccountingManage], section: "Libros y cierres"),
                Item("/app/accounting/fixed-assets", "Activos fijos", "accounting", [TenantPermissions.AccountingManage], section: "Libros y cierres"),
                Item("/app/expenses", "Gastos", "minus", [TenantPermissions.ExpensesManage], section: "Bancos y gastos"),
                Item("/app/expenses/recurring", "Gastos recurrentes", "refresh", [TenantPermissions.ExpensesManage], section: "Bancos y gastos"),
                Item("/app/banking", "Bancos y conciliaciones", "bank", [TenantPermissions.BankingManage], section: "Bancos y gastos"),
                Item("/app/payables", "Cuentas por pagar", "money", [TenantPermissions.PurchasesPay], section: "Pagos a proveedores"),
                Item("/app/supplier-advances", "Anticipos a proveedores", "add", [TenantPermissions.PurchasesPay], section: "Pagos a proveedores"),
                Item("/app/document-retention", "Retención documental", "shield", [TenantPermissions.DocumentRetentionManage], section: "Libros y cierres")
            ]),
        new("reports", "Reportes y auditoría", "Análisis comercial y financiero", "report",
            "hover:border-brand-500 hover:bg-violet-50/40", "bg-violet-50 text-violet-700",
            [
                Item("/app/reports", "Centro de reportes", "report", [TenantPermissions.ReportsRead], section: "Informes"),
                Item("/app/reports/financial-statements", "Estados financieros", "accounting", [TenantPermissions.ReportsRead], section: "Informes"),
                Item("/app/reports/cash-flow", "Flujo de efectivo", "trend", [TenantPermissions.ReportsRead], section: "Informes"),
                Item("/app/audit", "Auditoría", "clock", [TenantPermissions.AuditRead], section: "Control"),
                Item("/app/reports/customer-statement", "Estado de cuenta", "document", [TenantPermissions.ReceivablesManage, TenantPermissions.CustomersManage], section: "Informes")
            ]),
        new("platform", "Administración de plataforma", "Empresas y estado de acceso", "settings",
            "hover:border-brand-500 hover:bg-amber-50/40", "bg-amber-50 text-amber-700",
            [Item("/platform/tenants", "Empresas", "company", None, PlatformAdministrator)], External: true)
    ];

    public static IReadOnlyList<(NavigationModuleDefinition Module, string EntryPath)> GetVisibleModules(ClaimsPrincipal user) =>
        All.Select(module => (Module: module, EntryPath: module.GetEntryPath(user)))
            .Where(entry => entry.EntryPath is not null)
            .Select(entry => (entry.Module, entry.EntryPath!))
            .ToArray();

    public static NavigationModuleDefinition? GetModuleForPath(string path)
    {
        var route = All.Where(module => !module.External)
            .SelectMany(module => module.Items.Select(item => (Module: module, item.Href)))
            .Concat(All.Where(module => RouteAliases.ContainsKey(module.Key))
                .SelectMany(module => RouteAliases[module.Key].Select(href => (Module: module, Href: href))))
            .Where(entry => IsRouteMatch(path, entry.Href))
            .OrderByDescending(entry => entry.Href.Length)
            .Select(entry => entry.Module)
            .FirstOrDefault();
        return route;
    }

    public static IReadOnlyList<NavigationItemDefinition> GetVisibleItems(ClaimsPrincipal user, string? moduleKey) =>
        All.FirstOrDefault(module => module.Key == moduleKey)?.GetVisibleItems(user) ?? [];

    public static IReadOnlyList<NavigationSidebarSection> GetSidebarSections(
        ClaimsPrincipal user, string? moduleKey, string path)
    {
        var items = GetVisibleItems(user, moduleKey);
        if (items.Count == 0)
            return [];

        var activeHref = items.Where(item => item.MatchExact
                ? path.Equals(item.Href, StringComparison.OrdinalIgnoreCase)
                : IsRouteMatch(path, item.Href))
            .OrderByDescending(item => item.Href.Length)
            .FirstOrDefault()?.Href;

        // A workspace with only a few allowed screens needs no extra disclosure controls.
        if (items.Count <= 3)
            return [new NavigationSidebarSection("", items, activeHref)];

        return items.GroupBy(item => item.SidebarSection)
            .Select(group => new NavigationSidebarSection(
                group.Key, group.ToArray(),
                group.Any(item => item.Href == activeHref) ? activeHref : null))
            .ToArray();
    }

    private static NavigationItemDefinition Item(string href, string label, string icon, IReadOnlyList<string>? permissions = null,
        IReadOnlyList<string>? roles = null, bool exact = false, string section = "") =>
        new(href, label, icon, permissions ?? None, roles, exact, section);

    private static bool IsRouteMatch(string path, string href) =>
        path.Equals(href, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith($"{href.TrimEnd('/')}/", StringComparison.OrdinalIgnoreCase);
}
