using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class SupplierStatementBuilderTests
{
    [TestMethod]
    public void Build_OrdersTransactionsAndCarriesRunningBalanceFromOpening()
    {
        var supplierId = Guid.NewGuid();
        var data = new SupplierStatementData("Proveedor Demo", 250m,
        [
            new SupplierStatementMovement(Guid.NewGuid(), DateTimeOffset.Parse("2026-12-05T12:00:00Z"), "P-02",
                SupplierStatementEntryType.Payment, "Pago", 0m, 40m),
            new SupplierStatementMovement(Guid.NewGuid(), DateTimeOffset.Parse("2026-12-05T10:00:00Z"), "F-01",
                SupplierStatementEntryType.Invoice, "Factura", 100m, 0m),
            new SupplierStatementMovement(Guid.NewGuid(), DateTimeOffset.Parse("2026-12-05T13:00:00Z"), "NC-01",
                SupplierStatementEntryType.CreditNote, "Nota aplicada", 0m, 15m)
        ]);

        var report = SupplierStatementBuilder.Build(supplierId, "Proveedor Demo",
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), data);

        Assert.AreEqual(250m, report.OpeningBalance);
        Assert.AreEqual(100m, report.Invoiced);
        Assert.AreEqual(40m, report.Paid);
        Assert.AreEqual(15m, report.Credited);
        Assert.AreEqual(295m, report.ClosingBalance);
        Assert.AreEqual(200m, report.Entries[0].Balance);
        Assert.AreEqual(310m, report.Entries[1].Balance);
        Assert.AreEqual(295m, report.Entries[2].Balance);
    }

    [TestMethod]
    public void Build_EmptyPeriodKeepsOpeningBalanceAsClosingBalance()
    {
        var report = SupplierStatementBuilder.Build(Guid.NewGuid(), "Proveedor Demo",
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), new SupplierStatementData("Proveedor Demo", 52.347m, []));

        Assert.AreEqual(52.35m, report.OpeningBalance);
        Assert.AreEqual(52.35m, report.ClosingBalance);
        Assert.AreEqual(0m, report.Invoiced);
        Assert.AreEqual(0m, report.Paid);
        Assert.AreEqual(0, report.Entries.Count);
    }

    [TestMethod]
    public void Build_RejectsInvalidSupplierOrPeriod()
    {
        var data = new SupplierStatementData("Proveedor Demo", 0m, []);
        Assert.ThrowsException<ArgumentException>(() => SupplierStatementBuilder.Build(Guid.Empty, "Proveedor Demo",
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), data));
        Assert.ThrowsException<ArgumentException>(() => SupplierStatementBuilder.Build(Guid.NewGuid(), "Proveedor Demo",
            new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 1), data));
    }
}
