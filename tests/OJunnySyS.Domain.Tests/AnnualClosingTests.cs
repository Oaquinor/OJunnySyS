using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class AnnualClosingTests
{
    private static readonly ClosingBalance Equity = new(Guid.NewGuid(), "3201", "Resultados acumulados", AccountType.Equity, true, 0, 0);
    private static AnnualLedger Year(decimal revenue, decimal expense) =>
        new(2025, "DOP", new DateOnly(2026, 2, 1), Enumerable.Range(1, 12).ToArray(),
        [
            Equity,
            new(Guid.NewGuid(), "1000", "Caja", AccountType.Asset, true, revenue, expense),
            new(Guid.NewGuid(), "4000", "Ventas", AccountType.Revenue, true, 0, revenue),
            new(Guid.NewGuid(), "5000", "Costo", AccountType.Expense, true, expense, 0)
        ], revenue + expense, revenue + expense);

    [TestMethod]
    public void LossDebitsEquityAndBalancesToCents()
    {
        var preview = AnnualClosing.Preview(Year(67.13m, 120.41m), Equity.Id);
        Assert.AreEqual(-53.28m, preview.Result);
        Assert.AreEqual(53.28m, preview.Rows.Single(x => x.Account.Id == Equity.Id).Debit);
        Assert.AreEqual(preview.Debit, preview.Credit);
        Assert.AreEqual(0, preview.Blocks.Count);
    }

    [TestMethod]
    public void ZeroResultNeedsNoEquityMovement()
    {
        var preview = AnnualClosing.Preview(Year(0.01m, 0.01m), null);
        Assert.AreEqual(2, preview.Rows.Count);
        Assert.AreEqual(0m, preview.Result);
        Assert.AreEqual(0, preview.Blocks.Count);
    }

    [TestMethod]
    public void InvalidAccountAndJournalMismatchAreBlocked()
    {
        var ledger = Year(123.45m, 2.01m);
        Assert.ThrowsExactly<DomainException>(() => AnnualClosing.Preview(ledger, Guid.NewGuid()));
        Assert.IsFalse(AnnualClosing.IsDestination(Equity with { Active = false }));
        Assert.IsFalse(AnnualClosing.IsDestination(Equity with { Name = "Capital" }));
        Assert.IsFalse(AnnualClosing.IsDestination(Equity with { Type = AccountType.Asset }));
        var preview = AnnualClosing.Preview(ledger with { JournalDebit = 0m }, Equity.Id);
        Assert.AreEqual(121.44m, preview.Rows.Last().Credit);
        Assert.IsTrue(preview.Blocks.Any(x => x.Contains("mayor")));
    }
}
