using System.Text;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public static class AgingCsv
{
    public const int Limit = 100;
    public const int PageSize = 25;

    public static byte[] Write(ReceivablesAgingReport report) =>
        Build(report.AsOfDate, report.Page, report.TotalPages, report.OpenInvoices, report.TotalBalance,
            report.Items.Select(x => new Line(x.Number, x.CustomerName, x.DueDate, x.Total, x.AmountPaid,
                x.AdvanceApplied, x.ReturnedTotal, x.BalanceDue)));

    public static byte[] Write(PayablesAgingReport report) =>
        Build(report.AsOfDate, report.Page, report.TotalPages, report.OpenItems, report.TotalBalance,
            report.Items.Select(x => new Line(x.InvoiceNumber ?? x.Number, x.SupplierName, x.DueDate, x.Total,
                x.AmountPaid, x.CreditAmount, null, x.BalanceDue)), report.GoodsReceivedNotInvoicedBalance);

    private sealed record Line(string Number, string Party, DateOnly? Due, decimal Total, decimal Paid,
        decimal Applied, decimal? Returns, decimal Balance);

    private static string Text(string value) => CsvText.Escape(value.TrimStart().TrimStart('\uFEFF').TrimStart());

    private static byte[] Build(DateOnly date, int page, int pages, int count, decimal total,
        IEnumerable<Line> lines, decimal? grni = null)
    {
        var csv = new StringBuilder("\uFEFFTipo,Corte,Página,Páginas,Documento,Tercero,Vencimiento,Importe,Pagado,Créditos y anticipos,Devoluciones,Saldo,Cantidad,Saldo del resumen,GRNI fuera de deuda\r\n");
        var scope = FormattableString.Invariant($"{date:yyyy-MM-dd},{page},{pages}");
        decimal subtotal = 0;
        var rows = 0;
        foreach (var x in lines)
        {
            csv.AppendLine(FormattableString.Invariant($"Factura,{scope},{Text(x.Number)},{Text(x.Party)},{x.Due:yyyy-MM-dd},{x.Total:F2},{x.Paid:F2},{x.Applied:F2},{x.Returns:F2},{x.Balance:F2},,,"));
            subtotal += x.Balance;
            rows++;
        }
        csv.AppendLine(FormattableString.Invariant($"Resumen de página,{scope},,,,,,,,,{rows},{subtotal:F2},"));
        csv.AppendLine(FormattableString.Invariant($"Resumen global,{scope},,,,,,,,,{count},{total:F2},{grni:F2}"));
        return Encoding.UTF8.GetBytes(csv.ToString());
    }
}
