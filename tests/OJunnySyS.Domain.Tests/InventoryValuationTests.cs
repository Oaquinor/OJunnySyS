using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class InventoryValuationTests
{
    [TestMethod]
    public void Fractional_receipts_weight_cost_before_rounding()
    {
        var initial = InventoryValuation.AverageAfterReceipt(0m, 0m, 2.5m, 100m);
        Assert.AreEqual(100m, initial);
        Assert.AreEqual(103.3333m, InventoryValuation.AverageAfterReceipt(2.5m, initial, .5m, 120m));
        Assert.AreEqual(103.3333m, InventoryValuation.AverageAfterReceipt(5m, initial, 1m, 120m));
    }

    [TestMethod]
    public void Failed_sale_preserves_uncosted_stock()
    {
        var product = new Product(Guid.NewGuid(), "QA", "Cable", "Material", 150m, 2);
        Assert.ThrowsExactly<DomainException>(() => product.ConsumeInventory(3));
        Assert.AreEqual(2, product.StockOnHand);
        Assert.AreEqual(2, product.UncostedQuantity);
    }
}
