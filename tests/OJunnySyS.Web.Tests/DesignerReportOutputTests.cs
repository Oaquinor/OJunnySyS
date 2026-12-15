using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public class DesignerReportOutputTests
{
    [TestMethod]
    [DataRow("Factura de venta", DesignerReportSource.SaleReceipt, true, false)]
    [DataRow("Reporte de ventas", DesignerReportSource.SalesSummary, true, true)]
    [DataRow("Orden de compra", DesignerReportSource.PurchaseOrder, true, true)]
    [DataRow("Factura de servicios", DesignerReportSource.Unavailable, false, false)]
    [DataRow("Cotización comercial", DesignerReportSource.Unavailable, false, false)]
    [DataRow("Estado de resultados", DesignerReportSource.Unavailable, false, false)]
    [DataRow("Inventario general", DesignerReportSource.Unavailable, false, false)]
    [DataRow("Recibo de pago", DesignerReportSource.Unavailable, false, false)]
    [DataRow("Tipo legado con ventas en el título", DesignerReportSource.Unavailable, false, false)]
    public void OnlyTheSelectedSourceCanPrintOrExport(string type, DesignerReportSource expected, bool prints, bool exports)
    {
        var source = DesignerReportOutput.ForType(type);
        Assert.AreEqual(expected, source);
        Assert.AreEqual(prints, DesignerReportOutput.CanPrint(source, true));
        Assert.AreEqual(exports, DesignerReportOutput.CanExportCsv(source, true));
        Assert.IsFalse(DesignerReportOutput.CanPrint(source, false));
        Assert.IsFalse(DesignerReportOutput.CanExportCsv(source, false));
    }
}
