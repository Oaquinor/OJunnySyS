using Microsoft.VisualBasic.FileIO;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class FinancialStatementsCsvWriterTests
{
    [TestMethod]
    [DataRow(150, "0.00", "Cuadrado")]
    [DataRow(152, "2.00", "Revisar diferencia")]
    public void Write_KeepsTotalsAndBalanceInTheTenHeaderColumns(int assets, string delta, string status)
    {
        var start = new DateOnly(2026, 2, 1);
        var profit = new ProfitAndLossDto(start, start.AddDays(27),
            [new("401", "Venta, \"local\"", AccountType.Revenue, 150m)], [], 150m, 0m, 150m);
        var position = new FinancialPositionDto(profit.To, [], [], [], assets, 0m, 150m, 150m);
        var old = new ProfitAndLossDto(new(2026, 1, 1), new(2026, 1, 31),
            [new("401", "Venta", AccountType.Revenue, 100m)], [], 100m, 0m, 100m);
        var prior = new FinancialPositionDto(old.To, [], [], [], 100m, 0m, 100m, 100m);
        var data = FinancialStatementsCsvWriter.Write(profit, position, old, prior);
        using var stream = new MemoryStream(data);
        using var parser = new TextFieldParser(stream) { HasFieldsEnclosedInQuotes = true };
        parser.SetDelimiters(",");
        var rows = new List<string[]>();
        while (!parser.EndOfData)
        {
            var row = parser.ReadFields()!;
            Assert.AreEqual(10, row.Length, string.Join('|', row));
            rows.Add(row);
        }
        Assert.AreEqual("Tipo", rows[0][5]);
        Assert.AreEqual("Importe", rows[0][6]);
        Assert.AreEqual("Importe comparativo", rows[0][8]);
        Assert.AreEqual("Comparativo 2026-01-01 a 2026-01-31", rows[1][2]);
        Assert.AreEqual("Venta, \"local\"", rows.Single(r => r[3] == "401")[4]);
        var totals = rows.Where(r => r[5] == "Total").ToList();
        Assert.AreEqual(8, totals.Count);
        var total = totals.Single(r => r[2] == "Total ingresos");
        CollectionAssert.AreEqual(new[] { "", "", "Total", "150.00", "", "100.00" }, total[3..9]);
        var balance = rows.Single(r => r[2] == "Cuadre");
        CollectionAssert.AreEqual(new[] { "", "", "Estado de cuadre", delta, "", "0.00", status }, balance[3..]);
    }
}
