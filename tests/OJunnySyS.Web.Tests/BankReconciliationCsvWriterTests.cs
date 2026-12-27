using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Banking;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class BankReconciliationCsvWriterTests
{
    [TestMethod]
    public void Csv_ExplainsDifferenceAndPreservesMatchedAndOutstandingReferences()
    {
        var from = new DateOnly(2026, 12, 1);
        var end = new DateOnly(2026, 12, 20);
        var link = Guid.NewGuid();
        var dto = new BankReconciliationDto(Guid.NewGuid(), Guid.NewGuid(), "Banco QA", "DOP",
            Guid.NewGuid(), "1001", "BANCO-001", from, end, 100m, 125.25m,
            BankReconciliationStatus.Open, null,
            [new(Guid.NewGuid(), end, "Depósito", 25.25m, " =SUM(A1)", link),
             new(Guid.NewGuid(), end, "Cargo \"en revisión\"", -3.20m, "Ref,2", null)],
            [new(link, end, "AS-1", "Depósito", null, 25.25m)],
            [new(Guid.NewGuid(), end, "AS-2", "Cheque pendiente", null, -10.40m)],
            116m, -10.40m, 114.85m, 1.15m, 1);
        var csv = BankReconciliationCsvWriter.Write(dto);
        StringAssert.Contains(csv, "\"Diferencia (libros menos ajustado)\",\"\",\"\",\"\",\"\",\"DOP\",1.15");
        StringAssert.Contains(csv, "\"' =SUM(A1)\",\"AS-1\",\"Conciliado\",\"DOP\",25.25");
        StringAssert.Contains(csv, "\"Cargo \"\"en revisión\"\"\"");
        StringAssert.Contains(csv, "\"Ref,2\",\"\",\"Pendiente\",\"DOP\",-3.20");
        StringAssert.Contains(csv, "\"AS-2\",\"Pendiente\",\"DOP\",-10.40");
        StringAssert.Contains(csv, "\"Saldo en libros\",\"\",\"\",\"\",\"\",\"DOP\",116.00");
    }
}
