using System.Globalization;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Web.Presentation;

public static class InventoryKardexCsvWriter
{
    public static byte[] Write(InventoryKardexPageData report, IBusinessClock clock)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Fecha,Movimiento,Referencia,Entrada,Salida,Saldo,Costo unitario histórico,Unidades costeadas,Importe conocido firmado,Evidencia,Documento origen");
        csv.AppendLine(string.Join(',', CsvText.Escape("Producto"), CsvText.Escape($"{report.ProductName} · {report.ProductSku}")));
        csv.AppendLine(string.Join(',', CsvText.Escape("Almacén"), CsvText.Escape(report.WarehouseName)));
        csv.AppendLine(string.Join(',', CsvText.Escape("Período"), CsvText.Escape($"{report.From:yyyy-MM-dd} a {report.To:yyyy-MM-dd}")));
        csv.AppendLine(string.Join(',', CsvText.Escape("Saldo antes del período"), Amount(report.OpeningBalance)));
        foreach (var entry in report.Entries)
        {
            var incoming = entry.QuantityDelta > 0 ? entry.QuantityDelta : 0m;
            var outgoing = entry.QuantityDelta < 0 ? -entry.QuantityDelta : 0m;
            csv.Append(CsvText.Escape(clock.ToBusinessTime(entry.OccurredAtUtc).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(',')
                .Append(CsvText.Escape(entry.Type.ToString())).Append(',')
                .Append(CsvText.Escape(entry.Reference)).Append(',')
                .Append(Amount(incoming)).Append(',').Append(Amount(outgoing)).Append(',').Append(Amount(entry.BalanceAfter)).Append(',')
                .Append(entry.UnitCostSnapshot is { } cost ? Amount(cost) : "").Append(',')
                .Append(entry.CostedQuantitySnapshot is { } costed ? Amount(costed) : "").Append(',')
                .Append(entry.ValuationAmountSnapshot is { } value ? Amount(entry.QuantityDelta < 0 ? -value : value) : "").Append(',')
                .Append(entry.ValuationAmountSnapshot is null ? "Sin evidencia" : entry.CostedQuantitySnapshot < Math.Abs(entry.QuantityDelta) ? "Cobertura parcial" : "Con evidencia").Append(',')
                .Append(entry.SourceDocumentId?.ToString() ?? "").AppendLine();
        }
        csv.AppendLine(string.Join(',', CsvText.Escape("Saldo al corte"), Amount(report.ClosingBalance)));
        csv.AppendLine(string.Join(',', CsvText.Escape("Nota"), CsvText.Escape("Importes conocidos en todo el período; no representa saldo histórico valorizado. Los movimientos sin evidencia quedan vacíos.")));
        csv.AppendLine(string.Join(',', "Movimientos con evidencia", report.EvidencedEntries, "Total", report.TotalEntries));
        csv.AppendLine(string.Join(',', "Unidades costeadas", Amount(report.CostedQuantity), "Unidades movidas absolutas", Amount(report.AbsoluteQuantity)));
        csv.AppendLine(string.Join(',', "Entradas conocidas", Amount(report.KnownIncomingAmount), "Salidas conocidas", Amount(report.KnownOutgoingAmount)));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static string Amount(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
