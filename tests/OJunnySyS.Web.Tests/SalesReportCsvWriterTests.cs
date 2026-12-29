using System.Text;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class SalesReportCsvWriterTests
{
    [TestMethod]
    public void Write_AppendsDocumentStatusWithoutChangingExistingFinancialColumns()
    {
        var date = new DateOnly(2026, 12, 28);
        var at = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
        var report = new SalesReport(date, date, 1, 100m, 0m, 100m, [], [], [],
            Documents: [new("V-001", null, "Venta", at, "Cliente", null,
                100m, 0m, 100m, 20m, 50m, "Crédito", "Emitida", 30m)]);
        var csv = Encoding.UTF8.GetString(SalesReportCsvWriter.Write(report));
        StringAssert.Contains(csv, "Saldo actual,Estado del documento,Anticipos aplicados");
        StringAssert.Contains(csv, ",100.00,0.00,100.00,20.00,50.00,\"Emitida\",30.00");
    }
}
