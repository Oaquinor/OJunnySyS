using System.Globalization;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class PurchaseOrderCsvWriterTests
{
    [TestMethod]
    public void Export_preserves_historical_amounts_escapes_text_and_uses_invariant_numbers()
    {
        var order = new PurchaseOrderDto(Guid.NewGuid(), "OC-001", "=SUM(A1)", "Ref, compra", null,
            PurchaseStatus.PartiallyReceived, 94.4m, 0, 94.4m, DateTimeOffset.UtcNow,
            [new(Guid.NewGuid(), Guid.NewGuid(), "SKU-01", "Artículo \"A\"", 2, 1, 40m, 80m, .18m, 14.4m)],
            [], Guid.NewGuid(), 80m, 14.4m);
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-ES");
            var csv = PurchaseOrderCsvWriter.Write(order);
            StringAssert.Contains(csv, "\"'=SUM(A1)\"");
            StringAssert.Contains(csv, "\"Ref, compra\"");
            StringAssert.Contains(csv, "\"Artículo \"\"A\"\"\"");
            StringAssert.Contains(csv, ",2,1,40.00,80.00,0.18,14.40,94.40");
            StringAssert.Contains(csv, "TOTALES,,,,,,,,80.00,,14.40,94.40");
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
