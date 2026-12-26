using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class SalesInvoicePricingTests
{
    [TestMethod]
    public void ReviewVersion_IgnoresDecimalScaleAndOrderButDetectsPriceTaxAndQuantityChanges()
    {
        var id = Guid.NewGuid(); var otherId = Guid.NewGuid();
        var first = new SaleLine(id, "A", "Artículo", 100.00m, 2, .1800m);
        var other = new SaleLine(otherId, "B", "Segundo", 50m, 1, 0m);
        var version = SalesInvoicePricing.Version([first, other]);
        Assert.AreEqual(version, SalesInvoicePricing.Version([other, new SaleLine(id, "A", "Artículo", 100m, 2, .18m)]));
        Assert.AreNotEqual(version, SalesInvoicePricing.Version([new SaleLine(id, "A", "Artículo", 101m, 2, .18m), other]));
        Assert.AreNotEqual(version, SalesInvoicePricing.Version([new SaleLine(id, "A", "Artículo", 100m, 2, .20m), other]));
        Assert.AreNotEqual(version, SalesInvoicePricing.Version([new SaleLine(id, "A", "Artículo", 100m, 3, .18m), other]));
        var databaseScale = new SaleLine(id, "A", "Artículo", 81.00m, 2.0000m, .1800m, discountPercent: 0.00m);
        var previewScale = new SaleLine(id, "A", "Artículo", 81m, 2m, .18m, discountPercent: 0m);
        Assert.AreEqual(SalesInvoicePricing.Version([previewScale]), SalesInvoicePricing.Version([databaseScale]),
            "MySQL DECIMAL scale must not make an unchanged reviewed price appear stale.");
    }
}
