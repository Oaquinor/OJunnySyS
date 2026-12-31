using System.Globalization;
using System.Text;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Web.Presentation;

public static class FinancialStatementsCsvWriter
{
    public static byte[] Write(ProfitAndLossDto profit, FinancialPositionDto position,
        ProfitAndLossDto comparisonProfit, FinancialPositionDto comparisonPosition)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Informe,Período,Sección,Código,Cuenta,Tipo,Importe,% base,Importe comparativo,Variación");
        var period = $"{profit.From:yyyy-MM-dd} a {profit.To:yyyy-MM-dd}";
        var previousPeriod = $"{comparisonProfit.From:yyyy-MM-dd} a {comparisonProfit.To:yyyy-MM-dd}";

        AppendSection(csv, "Estado de resultados", period, $"Comparativo {previousPeriod}");
        AppendLines(csv, "Estado de resultados", period, "Ingresos", profit.Revenue,
            comparisonProfit.Revenue, profit.TotalRevenue);
        AppendTotal(csv, "Estado de resultados", period, "Total ingresos", profit.TotalRevenue,
            comparisonProfit.TotalRevenue);
        AppendLines(csv, "Estado de resultados", period, "Gastos", profit.Expenses,
            comparisonProfit.Expenses, profit.TotalRevenue);
        AppendTotal(csv, "Estado de resultados", period, "Total gastos", profit.TotalExpenses,
            comparisonProfit.TotalExpenses);
        AppendTotal(csv, "Estado de resultados", period, "Utilidad / pérdida neta", profit.NetIncome,
            comparisonProfit.NetIncome);

        var positionPeriod = $"Al {position.AsOfDate:yyyy-MM-dd}";
        var previousPositionPeriod = $"Al {comparisonPosition.AsOfDate:yyyy-MM-dd}";
        AppendSection(csv, "Situación financiera", positionPeriod, $"Comparativo {previousPositionPeriod}");
        AppendLines(csv, "Situación financiera", positionPeriod, "Activos", position.Assets,
            comparisonPosition.Assets, position.TotalAssets);
        AppendTotal(csv, "Situación financiera", positionPeriod, "Total activos", position.TotalAssets,
            comparisonPosition.TotalAssets);
        AppendLines(csv, "Situación financiera", positionPeriod, "Pasivos", position.Liabilities,
            comparisonPosition.Liabilities, position.TotalAssets);
        AppendTotal(csv, "Situación financiera", positionPeriod, "Total pasivos", position.TotalLiabilities,
            comparisonPosition.TotalLiabilities);
        AppendLines(csv, "Situación financiera", positionPeriod, "Patrimonio", position.Equity,
            comparisonPosition.Equity, position.TotalAssets);
        AppendTotal(csv, "Situación financiera", positionPeriod, "Patrimonio más resultado acumulado",
            position.TotalEquity, comparisonPosition.TotalEquity);
        AppendTotal(csv, "Situación financiera", positionPeriod, "Resultado acumulado",
            position.CurrentAndAccumulatedResult, comparisonPosition.CurrentAndAccumulatedResult);
        AppendTotal(csv, "Situación financiera", positionPeriod, "Pasivos más patrimonio",
            position.TotalLiabilities + position.TotalEquity,
            comparisonPosition.TotalLiabilities + comparisonPosition.TotalEquity);
        AppendSummary(csv, "Situación financiera", positionPeriod, "Cuadre", "Estado de cuadre",
            position.TotalAssets - position.TotalLiabilities - position.TotalEquity,
            comparisonPosition.TotalAssets - comparisonPosition.TotalLiabilities - comparisonPosition.TotalEquity,
            position.TotalAssets == position.TotalLiabilities + position.TotalEquity ? "Cuadrado" : "Revisar diferencia");

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static void AppendLines(StringBuilder csv, string report, string period, string section,
        IReadOnlyList<FinancialStatementLineDto> lines, IReadOnlyList<FinancialStatementLineDto> previousLines,
        decimal baseAmount)
    {
        var previousByCode = previousLines.ToDictionary(line => line.Code, StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            var previousAmount = previousByCode.GetValueOrDefault(line.Code)?.Amount ?? 0m;
            csv.Append(Csv(report)).Append(',').Append(Csv(period)).Append(',').Append(Csv(section)).Append(',')
                .Append(Csv(line.Code)).Append(',').Append(Csv(line.Name)).Append(',').Append(Csv(TypeLabel(line.Type))).Append(',')
                .Append(Number(line.Amount)).Append(',').Append(Number(FinancialStatementAnalysisBuilder.VerticalPercent(line.Amount, baseAmount))).Append(',')
                .Append(Number(previousAmount)).Append(',').Append(Csv(FinancialStatementAnalysisBuilder.FormatPercentageChange(line.Amount, previousAmount))).AppendLine();
        }
    }

    private static void AppendTotal(StringBuilder csv, string report, string period, string section,
        decimal amount, decimal previousAmount) =>
        AppendSummary(csv, report, period, section, "Total", amount, previousAmount,
            FinancialStatementAnalysisBuilder.FormatPercentageChange(amount, previousAmount));

    // Código y cuenta quedan vacíos. Tipo e importes ocupan las mismas columnas que en el detalle.
    private static void AppendSummary(StringBuilder csv, string report, string period, string section,
        string type, decimal amount, decimal previousAmount, string change) =>
        csv.AppendLine(string.Join(',', Csv(report), Csv(period), Csv(section), "", "", type,
            Number(amount), "", Number(previousAmount), Csv(change)));

    private static void AppendSection(StringBuilder csv, string report, string period, string section) =>
        csv.Append(Csv(report)).Append(',').Append(Csv(period)).Append(',').Append(Csv(section)).AppendLine(",,,,,,,");

    private static string Number(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Csv(string? value) => CsvText.Escape(value);
    private static string TypeLabel(AccountType type) => type switch
    {
        AccountType.Asset => "Activo",
        AccountType.Liability => "Pasivo",
        AccountType.Equity => "Patrimonio",
        AccountType.Revenue => "Ingreso",
        AccountType.Expense => "Gasto",
        _ => "—"
    };
}
