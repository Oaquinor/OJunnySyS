using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class FractionalRefundTests
{
    [TestMethod]
    public void SuccessiveRefundsReconcileCashAndOriginalTax()
    {
        var sellable = ReturnAllocation.Cumulative(1.25m, .375m, 187.50m, 33.75m);
        var combined = ReturnAllocation.Cumulative(1.25m, .5m, 187.50m, 33.75m);
        var full = ReturnAllocation.Cumulative(1.25m, 1.25m, 187.50m, 33.75m);
        Assert.AreEqual((56.25m, 10.13m), sellable);
        Assert.AreEqual((18.75m, 3.37m),
            (combined.Subtotal - sellable.Subtotal, combined.Tax - sellable.Tax));
        Assert.AreEqual(132.75m, full.Subtotal + full.Tax - combined.Subtotal - combined.Tax);
        Assert.AreEqual((187.50m, 33.75m), full);
    }
}
