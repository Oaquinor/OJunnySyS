using System.Globalization;
using System.Text;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public static class PurchaseOrderCsvWriter
{
    public static string Write(PurchaseOrderDto order)
    {
        var rows = new List<string> { "Orden,Proveedor,Referencia,SKU,Producto,Cantidad,Recibido,Costo unitario,Subtotal,Tasa impuesto,Impuesto,Total línea" };
        foreach (var line in order.Lines)
            rows.Add(string.Join(',', CsvText.Escape(order.Number), CsvText.Escape(order.SupplierName),
                CsvText.Escape(order.Reference), CsvText.Escape(line.Sku), CsvText.Escape(line.ProductName),
                line.Quantity.ToString(CultureInfo.InvariantCulture), line.ReceivedQuantity.ToString(CultureInfo.InvariantCulture),
                Amount(line.UnitCost), Amount(line.LineTotal), line.TaxRate.ToString("0.####", CultureInfo.InvariantCulture),
                Amount(line.TaxAmount), Amount(line.LineTotal + line.TaxAmount)));
        rows.Add(string.Join(',', "TOTALES", "", "", "", "", "", "", "", Amount(order.Subtotal), "", Amount(order.TaxAmount), Amount(order.Total)));
        return "\uFEFF" + string.Join("\r\n", rows);
    }

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
