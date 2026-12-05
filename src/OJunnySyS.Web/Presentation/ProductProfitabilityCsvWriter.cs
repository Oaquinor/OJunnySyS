using System.Globalization;
using System.Text;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public static class ProductProfitabilityCsvWriter
{
    public static byte[] Write(ProductProfitabilityReportDto report)
    {
        var csv = new StringBuilder();
        csv.AppendLine("SKU,Producto,Transacciones,Unidades vendidas,Unidades devueltas,Unidades netas,Venta neta,Costo conocido,Utilidad bruta,Margen bruto %,Unidades sin costo");
        foreach (var item in report.Items)
            csv.Append(CsvText.Escape(item.Sku)).Append(',').Append(CsvText.Escape(item.ProductName)).Append(',')
                .Append(item.Transactions.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(item.UnitsSold.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(item.UnitsReturned.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(item.NetUnits.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(item.NetRevenue.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(item.KnownCostOfGoods.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(item.GrossProfit.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                .Append(item.GrossMarginPercent?.ToString("0.00", CultureInfo.InvariantCulture) ?? "").Append(',')
                .Append(item.UncostedUnits.ToString(CultureInfo.InvariantCulture)).AppendLine();
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }
}
