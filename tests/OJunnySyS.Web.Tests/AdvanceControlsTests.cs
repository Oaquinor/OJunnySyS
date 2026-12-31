using OJunnySyS.Web.Components.Pages;
using OJunnySyS.Web.Components.Shared;

namespace OJunnySyS.Web.Tests;

[TestClass]
public class AdvanceControlsTests
{
    private static AdvanceBalanceTable.Entry Entry(string number) =>
        new(Guid.NewGuid(), number, Guid.NewGuid(), "Prueba", 40m, 0m, 40m, "Transferencia", "TR-1", new DateOnly(2026, 12, 31));

    [TestMethod]
    public void AmountMustRespectBothBalancesAndCents()
    {
        foreach (var limit in new[] { Math.Min(5.50m, 40m), Math.Min(40m, 5.50m) })
        {
            Assert.IsTrue(AdvanceAllocation.ValidAmount(.01m, limit));
            Assert.IsTrue(AdvanceAllocation.ValidAmount(5.50m, limit));
            foreach (var amount in new[] { -1m, 0m, .001m, 5.006m, 5.51m })
                Assert.IsFalse(AdvanceAllocation.ValidAmount(amount, limit));
        }
        Assert.IsFalse(AdvanceAllocation.ValidAmount(.01m, 0m));
    }

    [TestMethod]
    public async Task AmbiguousSearchHintsDisplayDifferentOriginals()
    {
        var a = Entry("AC-12345678aaaaaaaaaaaaaaaaaaaaaaaa");
        var b = Entry("AC-12345678bbbbbbbbbbbbbbbbbbbbbbbb");
        var state = new AdvanceBalanceTable.Selection();
        await state.RefreshAsync("", _ => Task.FromResult<IReadOnlyList<AdvanceBalanceTable.Entry>>([a, b]));
        Assert.AreEqual("AC-12345678", CommercialFolio.AdvanceHint(a.Number));
        Assert.AreEqual("ADV-12345678", CommercialFolio.AdvanceHint(b.Number.Replace("AC-", "ADV-")));
        Assert.AreEqual("AC-2026-15", CommercialFolio.AdvanceHint("AC-2026-15"));
        Assert.AreEqual(a.Number, state.Label(a));
        Assert.AreEqual(b.Number, state.Label(b));
        state.Select(b.Id);
        Assert.AreEqual(b.Id, state.Current?.Id);
    }

    [TestMethod]
    public async Task HiddenSelectionIsUpdatedAndRemovedWhenExhausted()
    {
        var a = Entry("ADV-98765432bbbbbbbbbbbbbbbbbbbbbbbb");
        var state = new AdvanceBalanceTable.Selection();
        await state.RefreshAsync("", _ => Task.FromResult<IReadOnlyList<AdvanceBalanceTable.Entry>>([a]));
        state.Select(a.Id);
        await state.RefreshAsync("otro", q => Task.FromResult<IReadOnlyList<AdvanceBalanceTable.Entry>>(
            q == a.Number ? [a with { RemainingAmount = 10m, AppliedAmount = 30m }] : []));
        Assert.IsTrue(state.Outside);
        Assert.AreEqual(10m, state.Choices.Single().RemainingAmount);
        await state.RefreshAsync("", _ => Task.FromResult<IReadOnlyList<AdvanceBalanceTable.Entry>>([]));
        Assert.IsNull(state.Current);
        Assert.IsFalse(state.Outside);
        Assert.IsFalse(state.Choices.Any());
    }
}
