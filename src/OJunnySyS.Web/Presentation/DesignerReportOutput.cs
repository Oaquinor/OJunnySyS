using System.Globalization;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public enum DesignerReportSource
{
    Unavailable,
    SaleReceipt,
    SalesSummary,
    PurchaseOrder
}

/// <summary>Controls which data source each designer document can use. Unknown types have no output.</summary>
public static class DesignerReportOutput
{
    public static DesignerReportSource ForType(string reportType) => reportType switch
    {
        "Factura de venta" => DesignerReportSource.SaleReceipt,
        "Reporte de ventas" => DesignerReportSource.SalesSummary,
        "Orden de compra" => DesignerReportSource.PurchaseOrder,
        _ => DesignerReportSource.Unavailable
    };

    public static bool CanPrint(DesignerReportSource source, bool hasPersistedData) =>
        hasPersistedData && source is DesignerReportSource.SaleReceipt or DesignerReportSource.SalesSummary or DesignerReportSource.PurchaseOrder;

    public static bool CanExportCsv(DesignerReportSource source, bool hasPersistedData) =>
        hasPersistedData && source is DesignerReportSource.SalesSummary or DesignerReportSource.PurchaseOrder;

    public static string WriteSalesCsv(IEnumerable<DailySalesSummary> days) =>
        "\uFEFFFecha,Total" + string.Concat(days.Select(day =>
            $"\r\n{day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)},{day.Total.ToString(CultureInfo.InvariantCulture)}"));
}
