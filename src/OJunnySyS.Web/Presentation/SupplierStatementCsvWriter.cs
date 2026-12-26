using System.Globalization;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public static class SupplierStatementCsvWriter
{
    public static byte[] Write(SupplierStatementReport report, IBusinessClock clock)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Fecha registrada,Referencia,Tipo,Detalle,Débito,Crédito,Saldo");
        csv.AppendLine(string.Join(',', CsvText.Escape("Proveedor"), CsvText.Escape(report.SupplierName)));
        csv.AppendLine(string.Join(',', CsvText.Escape("Período"), CsvText.Escape($"{report.From:yyyy-MM-dd} a {report.To:yyyy-MM-dd}")));
        csv.AppendLine(string.Join(',', CsvText.Escape("Saldo de apertura"), Amount(report.OpeningBalance)));
        foreach (var entry in report.Entries)
            csv.Append(CsvText.Escape(clock.ToBusinessTime(entry.OccurredAtUtc).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(',')
                .Append(CsvText.Escape(entry.Reference)).Append(',')
                .Append(CsvText.Escape(entry.Type switch
                {
                    SupplierStatementEntryType.Invoice => "Factura",
                    SupplierStatementEntryType.Payment => "Pago",
                    SupplierStatementEntryType.CreditNote => "Nota de crédito",
                    SupplierStatementEntryType.CreditApplication => "Crédito aplicado",
                    SupplierStatementEntryType.AdvanceApplication => "Anticipo aplicado",
                    _ => "Movimiento"
                })).Append(',')
                .Append(CsvText.Escape(entry.Description)).Append(',')
                .Append(Amount(entry.Debit)).Append(',').Append(Amount(entry.Credit)).Append(',').Append(Amount(entry.Balance)).AppendLine();
        csv.AppendLine(string.Join(',', CsvText.Escape("Saldo al corte"), Amount(report.ClosingBalance)));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static string Amount(decimal value) => CsvText.Escape(value.ToString("0.00", CultureInfo.InvariantCulture));
}
