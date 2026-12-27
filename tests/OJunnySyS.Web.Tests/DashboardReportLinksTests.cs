using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class DashboardReportLinksTests
{
    [TestMethod]
    public void SalesPeriod_RoundTripsDatesForReportDetail()
    {
        var from = new DateOnly(2026, 11, 1);
        var to = new DateOnly(2026, 11, 30);
        var href = DashboardReportLinks.SalesPeriod(from, to);

        Assert.AreEqual("/app/reports?from=2026-11-01&to=2026-11-30", href);
        Assert.IsTrue(DashboardReportLinks.TryParseSalesPeriod("2026-11-01", "2026-11-30", out var parsedFrom, out var parsedTo));
        Assert.AreEqual(from, parsedFrom);
        Assert.AreEqual(to, parsedTo);
    }

    [TestMethod]
    public void TryParseSalesPeriod_RejectsInvalidOrOversizedRanges()
    {
        Assert.IsFalse(DashboardReportLinks.TryParseSalesPeriod("2026-02-30", "2026-03-01", out _, out _));
        Assert.IsFalse(DashboardReportLinks.TryParseSalesPeriod("2026-02-02", "2026-02-01", out _, out _));
        Assert.IsFalse(DashboardReportLinks.TryParseSalesPeriod("2025-01-01", "2026-01-02", out _, out _));
    }
}
