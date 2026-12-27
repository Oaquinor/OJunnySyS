using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Restaurant;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class DiningOrderPreparationTests
{
    [TestMethod]
    public void IndividualPreparationOnlyUnlocksCheckoutAfterAllStationsAreComplete()
    {
        var actor = Guid.NewGuid();
        var order = new DiningOrder(Guid.NewGuid(), 42, actor, "[]", PrepStation.Kitchen | PrepStation.Bar, 100m);
        order.RecordPreparation(PrepStation.Kitchen, "[1]", false);
        Assert.AreEqual(PrepStation.None, order.Ready);
        Assert.AreEqual(1L, order.Revision);
        Assert.ThrowsExactly<DomainException>(() => order.CheckRevision(0));
        Assert.ThrowsExactly<DomainException>(() => order.RecordPayment(Guid.NewGuid(), actor, 100m, "[]"));

        order.RecordPreparation(PrepStation.Kitchen, "[1,2]", true);
        Assert.AreEqual(PrepStation.Kitchen, order.Ready);
        Assert.ThrowsExactly<DomainException>(() => order.RecordPreparation(PrepStation.Kitchen, "[]", true));
        Assert.ThrowsExactly<DomainException>(() => order.RecordPayment(Guid.NewGuid(), actor, 100m, "[]"));

        order.RecordPreparation(PrepStation.Bar, "[1,2,3]", true);
        var sale = Guid.NewGuid();
        order.RecordPayment(sale, actor, 100m, "[]");
        Assert.AreEqual(sale, order.SaleId);
        Assert.IsNull(order.OccupiedTable);
    }
}
