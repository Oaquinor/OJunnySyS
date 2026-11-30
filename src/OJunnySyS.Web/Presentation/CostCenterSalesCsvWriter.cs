using System.Globalization;
using System.Text;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public static class CostCenterSalesCsvWriter
{
    public static byte[] Write(CostCenterSalesReportDto report)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Código centro,Centro,Transacciones,Ingresos netos,Costo de ventas,Utilidad bruta");
        foreach (var center in report.Centers)
            csv.Append(CsvText.Escape(center.Code)).Append(',').Append(CsvText.Escape(center.Name)).Append(',')
                .Append(center.SalesCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Amount(center.Revenue)).Append(',').Append(Amount(center.CostOfGoods)).Append(',')
                .Append(Amount(center.GrossProfit)).AppendLine();
        csv.Append("TOTALES,,,").Append(Amount(report.TotalRevenue)).Append(',')
            .Append(Amount(report.TotalCostOfGoods)).Append(',').Append(Amount(report.GrossProfit)).AppendLine();
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
