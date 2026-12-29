namespace OJunnySyS.Application.Contracts;

public sealed record TenantPermission(string Code, string Name, string Description, string Group);

public static class TenantPermissions
{
    public const string ClaimType = "ojunnysy:permission";
    public const string RoleDisplayNameClaimType = "ojunnysy:role-name";

    public const string CooperativeRead = "cooperative.read";
    public const string CooperativeManage = "cooperative.manage";
    public const string CooperativeConfirm = "cooperative.confirm";
    public const string CooperativeLoanReview = "cooperative.loan.review";
    public const string CustomersManage = "customers.manage";
    public const string ProductsManage = "products.manage";
    public const string RecruitmentRead = "hr.candidates.read";
    public const string DraftRead = "hr.drafts.read";
    public const string RecruitmentManage = "hr.recruitment";
    public const string RecruitmentHire = "hr.hire";
    public const string CrmManage = "crm.manage";
    public const string CrmSegmentsManage = "crm.segments.manage";
    public const string InventoryManage = "inventory.manage";
    public const string PosUse = "pos.use";
    public const string RestaurantKitchenPrepare = "restaurant.kitchen.prepare";
    public const string RestaurantBarPrepare = "restaurant.bar.prepare";
    public const string PosConfigure = "pos.configure";
    public const string SalesInvoicesManage = "sales-invoices.manage";
    public const string SalesRead = "sales.read";
    public const string SalesReturn = "sales.return";
    public const string TrainingManage = "training.manage";
    public const string PropertyManage = "properties.manage";
    public const string WorkshopManage = "workshop.manage";
    public const string WorkshopApprove = "workshop.approve";
    public const string SalesQuotesManage = "sales-quotes.manage";
    public const string PayrollManage = "payroll.manage";
    public const string PayrollPost = "payroll.post";
    public const string ReceiptReverse = "receivables.reverse";
    public const string ReceivablesView = "receivables.view";
    public const string ReceivablesManage = "receivables.manage";
    public const string ReceivablesCollect = "receivables.collect";
    public const string ReceivablesHistory = "receivables.history";
    public const string PurchasesManage = "purchases.manage";
    public const string PurchasesApprove = "purchases.approve";
    public const string PurchasesPay = "purchases.pay";
    public const string ExpensesManage = "expenses.manage";
    public const string ExpensesApprove = "expenses.approve";
    public const string AccountingManage = "accounting.manage";
    public const string ReportsRead = "reports.read";
    public const string BankingManage = "banking.manage";
    public const string CompanyManage = "company.manage";
    public const string PaymentMethodsManage = "payment-methods.manage";
    public const string DiscountsApply = "sales.discounts.apply";
    public const string SalesPricesOverride = "sales.prices.override";
    public const string AuditRead = "audit.read";
    public const string DocumentRetentionManage = "documents.retention.manage";

    public static readonly IReadOnlyList<TenantPermission> All =
    [
        new(CooperativeRead, "Consultar cooperativa", "Consultar afiliados, ahorro y solicitudes de préstamo.", "Cooperativa"),
        new(CooperativeManage, "Preparar cooperativa", "Registrar afiliados, cuentas y borradores; no permite confirmar movimientos.", "Cooperativa"),
        new(CooperativeLoanReview, "Dictaminar solicitudes de préstamo", "Registrar dictamen interno de otra persona; no autoriza desembolsos ni contratos.", "Cooperativa"),
        new(CooperativeConfirm, "Confirmar ahorro", "Confirmar movimientos preparados por otra persona. Requiere consulta de cooperativa.", "Cooperativa"),
        new(CustomersManage, "Clientes", "Consultar, crear y actualizar clientes y su actividad.", "CRM"),
        new(RecruitmentRead, "Leer candidaturas", "Consultar candidatos, agenda e informes de selección.", "RRHH"),
        new(DraftRead, "Leer borradores de empleados", "Consultar borradores de RRHH desde Reclutamiento.", "RRHH"),
        new(RecruitmentManage, "Reclutamiento", "Administrar vacantes, entrevistas y ofertas internas.", "RRHH"),
        new(RecruitmentHire, "Contratación", "Confirmar contrataciones y vincular borradores de empleados.", "RRHH"),
        new(CrmManage, "Oportunidades y tareas", "Gestionar oportunidades, seguimientos y tareas.", "CRM"),
        new(CrmSegmentsManage, "Segmentos CRM", "Crear segmentos y consultar sus integrantes.", "CRM"),
        new(ProductsManage, "Productos e impuestos", "Administrar productos, precios, categorías e impuestos.", "Inventario"),
        new(InventoryManage, "Almacenes e inventario", "Administrar almacenes, existencias y ajustes.", "Inventario"),
        new(PosUse, "Punto de venta y caja", "Abrir turnos, cobrar ventas y gestionar cajas.", "Ventas"),
        new(RestaurantKitchenPrepare, "Preparar comandas de cocina", "Marcar como listos los artículos asignados a cocina.", "Restaurante"),
        new(RestaurantBarPrepare, "Preparar comandas de barra", "Marcar como listos los artículos asignados a barra.", "Restaurante"),
        new(PosConfigure, "Terminales POS", "Crear terminales y asignarles almacenes.", "Ventas"),
        new(SalesRead, "Historial de ventas", "Consultar ventas, comprobantes y reportes comerciales.", "Ventas"),
        new(SalesReturn, "Devoluciones", "Registrar devoluciones y reembolsos de ventas.", "Ventas"),
        new(SalesInvoicesManage, "Facturación administrativa", "Revisar y emitir facturas a crédito sin operar el POS.", "Ventas"),
        new(TrainingManage, "Capacitación", "Gestionar cursos, cohortes e inscripciones internas de adultos.", "Capacitación"),
        new(PropertyManage, "Bienes raíces", "Registrar inmuebles y agendar visitas internas.", "Bienes raíces"),
        new(WorkshopManage, "Taller", "Registrar, diagnosticar, presupuestar y entregar equipos.", "Taller"),
        new(WorkshopApprove, "Autorizar presupuestos", "Autorizar internamente órdenes de taller. Requiere acceso a Taller.", "Taller"),
        new(SalesQuotesManage, "Cotizaciones", "Crear, actualizar y convertir cotizaciones.", "Ventas"),
        new(PayrollManage, "Preparar nómina", "Gestionar empleados, calcular y revisar períodos.", "Recursos humanos"),
        new(PayrollPost, "Contabilizar nómina", "Registrar nómina revisada. Requiere preparar nómina.", "Recursos humanos"),
        new(ReceiptReverse, "Revertir cobros", "Compensar recibos en efectivo de un turno abierto. Requiere consultar el historial de cobros.", "Finanzas"),
        new(ReceivablesView, "Consultar cartera", "Consultar saldos y vencimientos sin registrar abonos.", "Finanzas"),
        new(ReceivablesHistory, "Historial de cobros", "Consultar recibos de clientes; no permite registrar ni revertir cobros.", "Finanzas"),
        new(ReceivablesCollect, "Registrar cobros", "Registrar abonos de clientes y cobros iniciales de facturas; no permite revertirlos.", "Finanzas"),
        new(ReceivablesManage, "Cuentas por cobrar (acceso integral)", "Consultar cartera e historial, registrar abonos y gestionar anticipos. Conserva el acceso existente.", "Finanzas"),
        new(PurchasesManage, "Compras y proveedores", "Gestionar proveedores, órdenes y recepciones.", "Compras"),
        new(PurchasesApprove, "Aprobar solicitudes de compra", "Aprobar o rechazar solicitudes antes de emitir órdenes.", "Compras"),
        new(PurchasesPay, "Pagos a proveedores", "Registrar abonos de cuentas por pagar.", "Compras"),
        new(ExpensesManage, "Gastos operativos", "Registrar y consultar gastos operativos pagados.", "Finanzas"),
        new(ExpensesApprove, "Aprobar gastos", "Aprobar o rechazar solicitudes antes de registrar el pago.", "Finanzas"),
        new(AccountingManage, "Contabilidad", "Administrar catálogo de cuentas y asientos contables.", "Finanzas"),
        new(ReportsRead, "Reportes", "Consultar y exportar reportes de la empresa.", "Análisis"),
        new(BankingManage, "Bancos y conciliaciones", "Administrar cuentas y conciliar extractos.", "Finanzas"),
        new(CompanyManage, "Empresa e impuestos", "Cambiar datos, impuestos y configuración del negocio.", "Empresa"),
        new(PaymentMethodsManage, "Medios de pago", "Configurar medios de pago y sus cuentas contables.", "Empresa"),
        new(DiscountsApply, "Descuentos", "Autorizar descuentos en POS y facturación administrativa.", "Ventas"),
        new(SalesPricesOverride, "Precios manuales", "Modificar precios por artículo al emitir facturas administrativas.", "Ventas"),
        new(AuditRead, "Auditoría", "Consultar el historial de cambios y sus responsables.", "Administración"),
        new(DocumentRetentionManage, "Conservación documental", "Consultar soportes privados y gestionar bloqueos legales de conservación.", "Administración")
    ];

    public static IReadOnlySet<string> ForBuiltInRole(string role) => role switch
    {
        "Administrator" => All.Select(x => x.Code).ToHashSet(StringComparer.Ordinal),
        "Manager" => All.Where(x => x.Code is not (PayrollManage or PayrollPost or ReceiptReverse or PaymentMethodsManage or RecruitmentHire or DraftRead or CooperativeRead or CooperativeManage or CooperativeConfirm or CooperativeLoanReview or SalesPricesOverride)).Select(x => x.Code).ToHashSet(StringComparer.Ordinal),
        "Salesperson" => new HashSet<string>([CustomersManage, CrmManage, SalesQuotesManage, ReceivablesManage], StringComparer.Ordinal),
        "Cashier" => new HashSet<string>([CustomersManage, PosUse, SalesRead, SalesReturn, ReceivablesManage], StringComparer.Ordinal),
        "PurchasingAgent" => new HashSet<string>([PurchasesManage], StringComparer.Ordinal),
        _ => new HashSet<string>(StringComparer.Ordinal)
    };

    public static bool IsValid(string? code) => All.Any(x => x.Code.Equals(code, StringComparison.Ordinal));
}
