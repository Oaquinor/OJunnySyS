using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class CustomerStatementRefundTests
{
    [TestMethod]
    public void GrossStatement_SeparatesSalesCollectionsCreditsAndRefunds()
    {
        var sale = Guid.NewGuid(); var now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var data = new CustomerStatementData(0m, [
            new(sale, now, "F-1", CustomerStatementEntryType.Sale, "Factura", null, 100m, 0m),
            new(sale, now.AddHours(1), "RC-1", CustomerStatementEntryType.Payment, "Cobro", null, 0m, 60m),
            new(sale, now.AddDays(1), "NC-1", CustomerStatementEntryType.CreditNote, "Nota", null, 0m, 70m),
            new(sale, now.AddDays(1), "NC-1", CustomerStatementEntryType.Refund, "Reembolso", null, 30m, 0m)]);
        var report = CustomerStatementBuilder.Build(Guid.NewGuid(), "Cliente", new(2026, 12, 1), new(2026, 12, 31), data);
        Assert.AreEqual(0m, report.ClosingBalance);
        Assert.AreEqual(100m, report.Invoiced); Assert.AreEqual(60m, report.Collected);
        Assert.AreEqual(70m, report.Credited); Assert.AreEqual(30m, report.Refunded);
        Assert.AreEqual(130m, report.TotalDebits); Assert.AreEqual(130m, report.TotalCredits);
        Assert.AreEqual(CustomerStatementEntryType.CreditNote, report.Entries[2].Type);
        Assert.AreEqual(CustomerStatementEntryType.Refund, report.Entries[3].Type);
    }
}
