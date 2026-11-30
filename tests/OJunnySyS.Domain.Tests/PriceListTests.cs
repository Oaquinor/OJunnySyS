using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class PriceListTests
{
    [TestMethod]
    public void PriceList_NormalizesNameAndRequiresExpectedRevisionForChanges()
    {
        var list = new PriceList(Guid.NewGuid(), "  Cliente mayorista ", "  Volumen  ");

        Assert.AreEqual("Cliente mayorista", list.Name);
        Assert.AreEqual("CLIENTE MAYORISTA", list.NormalizedName);
        Assert.AreEqual("Volumen", list.Description);
        Assert.AreEqual(1, list.Revision);

        list.Rename("Distribuidor", null, list.Revision);
        Assert.AreEqual(2, list.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => list.SetActive(false, 1));
        Assert.Throws<DomainException>(() => new PriceList(Guid.NewGuid(), "x"));
    }

    [TestMethod]
    public void ProductPrice_ValidatesAndRoundsCurrencyPrecision()
    {
        var price = new ProductPrice(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 12.345m);

        Assert.AreEqual(12.35m, price.UnitPrice);
        Assert.Throws<DomainException>(() => price.SetUnitPrice(-0.01m));
        Assert.Throws<DomainException>(() => new ProductPrice(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), 1m));
    }
}
