using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class ElectronicFiscalRepresentationPageBuilderTests
{
    [TestMethod]
    public void Build_splits_long_details_and_calculates_intermediate_page_subtotals()
    {
        var lines = new[]
        {
            Line(1, 1, 10m, 1.8m),
            Line(2, 4, 20m, 0m),
            Line(3, 2, 30m, 4.8m),
            Line(4, 0, 40m, 0m),
            Line(5, 1, 50m, 9m),
            Line(6, 4, 60m, 0m),
            Line(7, 1, 70m, 12.6m),
            Line(8, 4, 80m, 0m)
        };

        var pages = ElectronicFiscalRepresentationPageBuilder.Build(lines);

        Assert.AreEqual(2, pages.Count);
        Assert.AreEqual(1, pages[0].Number);
        Assert.AreEqual(2, pages[0].Count);
        Assert.IsFalse(pages[0].IsLastPage);
        Assert.AreEqual(6, pages[0].Lines.Count);
        Assert.AreEqual(90m, pages[0].TaxableSubtotal);
        Assert.AreEqual(80m, pages[0].ExemptSubtotal);
        Assert.AreEqual(15.6m, pages[0].TotalTax);
        Assert.AreEqual(2, pages[1].Number);
        Assert.IsTrue(pages[1].IsLastPage);
        Assert.AreEqual(70m, pages[1].TaxableSubtotal);
        Assert.AreEqual(80m, pages[1].ExemptSubtotal);
        Assert.AreEqual(12.6m, pages[1].TotalTax);
    }

    [TestMethod]
    public void Build_keeps_a_short_representation_on_one_final_page()
    {
        var pages = ElectronicFiscalRepresentationPageBuilder.Build([Line(1, 1, 100m, 18m)]);

        Assert.AreEqual(1, pages.Count);
        Assert.IsTrue(pages[0].IsLastPage);
        Assert.AreEqual(100m, pages[0].TaxableSubtotal);
    }

    private static ElectronicFiscalRepresentationLineDto Line(int number, int indicator, decimal value, decimal tax) =>
        new(number, new string('A', 80), null, 1m, value, 0m, tax, value,
            indicator == 4, indicator);
}
