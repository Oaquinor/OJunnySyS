using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class AnnualClosingCsvWriterTests
{
    [TestMethod]
    public void Write_ExportsBalancedPreviewWithEscapedCompanyAndDoesNotPost()
    {
        var retained = new ClosingBalance(Guid.NewGuid(), "3-10", "Resultados acumulados",
            AccountType.Equity, true, 0m, 40m);
        var ledger = new AnnualLedger(2025, "DOP", new DateOnly(2026, 12, 21),
            Enumerable.Range(1, 12).ToArray(),
            [
                new(Guid.NewGuid(), "1-01", "Caja", AccountType.Asset, true, 100m, 0m),
                new(Guid.NewGuid(), "4-01", "Ventas", AccountType.Revenue, true, 0m, 100m),
                new(Guid.NewGuid(), "5-01", "Gastos", AccountType.Expense, true, 40m, 0m),
                retained
            ], 140m, 140m, "=QA, \"Demo\"");

        var proposal = AnnualClosing.Preview(ledger, retained.Id);
        var csv = AnnualClosingCsvWriter.Write(ledger, proposal, retained);

        Assert.IsTrue(csv.StartsWith("\uFEFF", StringComparison.Ordinal));
        Assert.IsTrue(csv.Contains("\"Control\",\"'=QA, \"\"Demo\"\"\",", StringComparison.Ordinal));
        Assert.IsTrue(csv.Contains("\"Resultado\",\"Resultado del ejercicio\",\"\",2025,\"DOP\",,,60.00", StringComparison.Ordinal));
        Assert.IsTrue(csv.Contains("\"Totales\",\"Propuesta\",\"\",2025,\"DOP\",100.00,100.00,0.00", StringComparison.Ordinal));
        Assert.IsTrue(csv.Contains("\"Control\",\"PROPUESTA NO CONTABILIZADA\",", StringComparison.Ordinal));
        Assert.AreEqual(100m, proposal.Debit);
        Assert.AreEqual(100m, proposal.Credit);
        Assert.AreEqual(140m, ledger.JournalDebit);
        Assert.AreEqual(140m, ledger.JournalCredit);
    }
}
