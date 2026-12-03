using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class TaxProfileTests
{
    [TestMethod]
    public void Accepts_DGII_tax_indicators_only_with_their_matching_rate()
    {
        var profile = new TaxProfile(Guid.NewGuid(), "ITBIS18", "ITBIS 18 %", 0.18m, DgiiTaxIndicator.Itbis18Percent);

        Assert.AreEqual(DgiiTaxIndicator.Itbis18Percent, profile.DgiiTaxIndicator);
        Assert.Throws<DomainException>(() => new TaxProfile(Guid.NewGuid(), "EXENTO", "Exento", 0.18m, DgiiTaxIndicator.Exempt));
        Assert.Throws<DomainException>(() => new TaxProfile(Guid.NewGuid(), "ITBIS16", "ITBIS 16 %", 0.18m, DgiiTaxIndicator.Itbis16Percent));
    }

    [TestMethod]
    public void Sale_line_keeps_the_DGII_classification_as_a_historical_snapshot()
    {
        var line = new SaleLine(Guid.NewGuid(), "SKU-1", "Artículo", 100m, 1, 0.18m,
            dgiiTaxIndicator: DgiiTaxIndicator.Itbis18Percent);

        Assert.AreEqual(DgiiTaxIndicator.Itbis18Percent, line.DgiiTaxIndicator);
        Assert.AreEqual(18m, line.TaxAmount);
    }
}
