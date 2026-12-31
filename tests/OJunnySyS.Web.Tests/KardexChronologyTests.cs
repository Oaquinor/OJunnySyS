using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class KardexChronologyTests
{
    private static InventoryKardexMovement M(int id, decimal before, decimal after) =>
        new(Guid.Parse($"00000000-0000-0000-0000-{id:D12}"), DateTimeOffset.UnixEpoch,
            InventoryMovementType.StockAdjustment, after - before, after, id.ToString());

    [TestMethod]
    public void Moving_to_the_last_balance_first_must_not_drop_a_cycle()
    {
        var batch = new[] { M(1, 4m, 5m), M(3, 3m, 4m), M(2, 4m, 3m) };
        var result = KardexChronology.Reconcile(batch, 4m);
        CollectionAssert.AreEqual(new[] { "2", "3", "1" }, result.Select(x => x.Reference).ToArray());
        Assert.AreEqual(5m, KardexChronology.ClosingOfChangingGroup(batch));
    }

    [TestMethod]
    public void Equal_times_remain_stable_at_the_page_boundary_and_preserve_decimals()
    {
        var rows = Enumerable.Range(1, 52).Select(i => i % 2 == 0
            ? M(i, 2m, 2.0001m) : M(i, 2.0001m, 2m)).ToArray();
        var forward = KardexChronology.Reconcile(rows, 2.0001m);
        var reverse = KardexChronology.Reconcile(rows.Reverse().ToArray(), 2.0001m);
        CollectionAssert.AreEqual(forward.ToArray(), reverse.ToArray());
        Assert.AreEqual(52, forward.Select(x => x.Id).Distinct().Count());
        Assert.AreEqual(2.0001m, forward[49].BalanceAfter);
        Assert.AreEqual(2.0001m, forward[^1].BalanceAfter);
    }

    [TestMethod]
    public void Separate_sequences_are_not_joined_with_an_invented_balance()
    {
        Assert.Throws<DomainException>(() => KardexChronology.Reconcile([M(1, 0, 1), M(2, 3, 4)], 0m));
        Assert.Throws<DomainException>(() => KardexChronology.Reconcile([M(1, 0, 1), M(2, 0, 2)], 0m));
    }
}
