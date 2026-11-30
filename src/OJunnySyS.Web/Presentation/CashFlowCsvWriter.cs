using System.Globalization;
using System.Text;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public static class CashFlowCsvWriter
{
    public static byte[] Write(CashFlowDto report)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Resumen,Desde,Hasta,Saldo inicial,Entradas,Salidas,Saldo final");
        csv.Append("Flujo de efectivo,")
            .Append(report.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
            .Append(report.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
            .Append(Amount(report.OpeningBalance)).Append(',').Append(Amount(report.TotalInflows)).Append(',')
            .Append(Amount(report.TotalOutflows)).Append(',').Append(Amount(report.ClosingBalance)).AppendLine();
        csv.AppendLine();
        csv.AppendLine("Cuenta,Nombre,Saldo inicial,Entradas,Salidas,Saldo final");
        foreach (var account in report.Accounts)
            csv.Append(CsvText.Escape(account.Code)).Append(',').Append(CsvText.Escape(account.Name)).Append(',')
                .Append(Amount(account.OpeningBalance)).Append(',').Append(Amount(account.Inflows)).Append(',')
                .Append(Amount(account.Outflows)).Append(',').Append(Amount(account.ClosingBalance)).AppendLine();
        csv.AppendLine();
        csv.AppendLine("Fecha,Entradas,Salidas,Saldo acumulado");
        foreach (var day in report.Days)
            csv.Append(day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(Amount(day.Inflows)).Append(',').Append(Amount(day.Outflows)).Append(',')
                .Append(Amount(day.ClosingBalance)).AppendLine();
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
