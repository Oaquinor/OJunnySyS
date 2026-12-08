using System.Security.Claims;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Navigation;

public sealed record NavigationItemDefinition(
    string Href,
    string Label,
    string Icon,
    IReadOnlyList<string> AnyPermissions,
    IReadOnlyList<string>? AnyRoles = null,
    bool MatchExact = false);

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
        new("management", "Gestión comercial", "CRM, clientes, productos y compras", "home",
            "hover:border-brand-500 hover:bg-brand-50/40", "bg-brand-50 text-brand-600",
            [
                Item("/app", "Resumen", "home", [TenantPermissions.ReportsRead, TenantPermissions.SalesRead], exact: true),
                Item("/app/customers", "Clientes", "people", [TenantPermissions.CustomersManage]),
                Item("/app/products", "Productos", "catalog", [TenantPermissions.ProductsManage]),
                Item("/app/products/prices", "Listas de precios", "price", [TenantPermissions.ProductsManage]),
                Item("/app/crm", "Oportunidades y tareas", "trend", [TenantPermissions.CrmManage]),
                Item("/app/crm/segments", "Segmentos CRM", "target", [TenantPermissions.CrmSegmentsManage]),
                Item("/app/inventory/adjustments", "Ajustes de inventario", "inventory", [TenantPermissions.InventoryManage]),
                Item("/app/inventory/warehouses", "Almacenes", "warehouse", [TenantPermissions.InventoryManage]),
                Item("/app/suppliers", "Proveedores", "people", [TenantPermissions.PurchasesManage]),
                Item("/app/purchase-invoices", "Facturas de proveedores", "document", [TenantPermissions.PurchasesManage]),
                Item("/app/fiscal/incoming", "Buzón de e-CF", "document", [TenantPermissions.PurchasesManage]),
                Item("/app/purchase-credit-notes", "Devoluciones y notas de crédito", "return", [TenantPermissions.PurchasesManage]),
                Item("/app/purchases", "Órdenes de compra", "cart", [TenantPermissions.PurchasesManage]),
                Item("/app/purchase-requests", "Solicitudes de compra", "cart", [TenantPermissions.PurchasesManage, TenantPermissions.PurchasesApprove]),
                Item("/app/workspace", "Mi empresa", "company", None, Administrator),
                Item("/app/workspace/billing", "Plan y facturas", "document", None, Administrator),
                Item("/app/users", "Usuarios y accesos", "user", None, Administrator),
                Item("/app/settings", "Empresa e impuestos", "settings", [TenantPermissions.CompanyManage]),
                Item("/app/settings/custom-fields", "Atributos personalizados", "settings", [TenantPermissions.CompanyManage]),
                Item("/app/settings/electronic-invoicing", "Facturación electrónica", "document", [TenantPermissions.CompanyManage]),
                Item("/app/settings/electronic-certification", "Certificación e-CF", "check", [TenantPermissions.CompanyManage])
            ]),
        new("sales", "Ventas y caja", "POS, turnos, cobros y ventas", "pos",
            "hover:border-brand-500 hover:bg-emerald-50/40", "bg-emerald-50 text-emerald-700",
            [
                Item("/app/pos", "Punto de venta", "pos", [TenantPermissions.PosUse]),
                Item("/app/cash", "Caja y arqueo", "cash", [TenantPermissions.PosUse]),
                Item("/app/pos/registers", "Terminales POS", "pos", [TenantPermissions.PosConfigure]),
                Item("/app/settings/payments", "Medios de pago", "money", [TenantPermissions.PaymentMethodsManage]),
                Item("/app/sales/invoices/new", "Facturación", "document", [TenantPermissions.SalesInvoicesManage]),
                Item("/app/sales/quotes", "Cotizaciones", "quote", [TenantPermissions.SalesQuotesManage]),
                Item("/app/sales", "Historial de ventas", "document", [TenantPermissions.SalesRead]),
                Item("/app/receivables", "Cuentas por cobrar", "money", [TenantPermissions.ReceivablesManage]),
                Item("/app/customer-advances", "Anticipos de clientes", "add", [TenantPermissions.ReceivablesManage])
            ]),
        new("accounting", "Contabilidad", "Finanzas, bancos y gastos", "document",
            "hover:border-brand-500 hover:bg-sky-50/40", "bg-sky-50 text-sky-700",
            [
                Item("/app/accounting", "Contabilidad", "accounting", [TenantPermissions.AccountingManage]),
                Item("/app/accounting/cost-centers", "Centros de costo", "cost-center", [TenantPermissions.AccountingManage]),
                Item("/app/accounting/periods", "Cierres contables", "calendar", [TenantPermissions.AccountingManage]),
                Item("/app/accounting/budgets", "Presupuestos", "accounting", [TenantPermissions.AccountingManage]),
                Item("/app/expenses", "Gastos", "minus", [TenantPermissions.ExpensesManage]),
                Item("/app/expenses/recurring", "Gastos recurrentes", "refresh", [TenantPermissions.ExpensesManage]),
                Item("/app/banking", "Bancos y conciliaciones", "bank", [TenantPermissions.BankingManage]),
                Item("/app/payables", "Cuentas por pagar", "money", [TenantPermissions.PurchasesPay]),
                Item("/app/supplier-advances", "Anticipos a proveedores", "add", [TenantPermissions.PurchasesPay]),
                Item("/app/document-retention", "Retención documental", "shield", [TenantPermissions.DocumentRetentionManage])
            ]),
        new("reports", "Reportes y auditoría", "Análisis comercial y financiero", "report",
            "hover:border-brand-500 hover:bg-violet-50/40", "bg-violet-50 text-violet-700",
            [
                Item("/app/reports", "Centro de reportes", "report", [TenantPermissions.ReportsRead]),
                Item("/app/reports/financial-statements", "Estados financieros", "accounting", [TenantPermissions.ReportsRead]),
                Item("/app/reports/cash-flow", "Flujo de efectivo", "trend", [TenantPermissions.ReportsRead]),
                Item("/app/audit", "Auditoría", "clock", [TenantPermissions.AuditRead]),
                Item("/app/reports/customer-statement", "Estado de cuenta", "document", [TenantPermissions.ReceivablesManage, TenantPermissions.CustomersManage])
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

    private static NavigationItemDefinition Item(string href, string label, string icon, IReadOnlyList<string>? permissions = null,
        IReadOnlyList<string>? roles = null, bool exact = false) =>
        new(href, label, icon, permissions ?? None, roles, exact);

    private static bool IsRouteMatch(string path, string href) =>
        path.Equals(href, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith($"{href.TrimEnd('/')}/", StringComparison.OrdinalIgnoreCase);
}
