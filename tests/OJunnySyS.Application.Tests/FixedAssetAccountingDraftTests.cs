using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class FixedAssetAccountingDraftTests
{
    private static ChartAccountDto Account(AccountType type, bool active = true) =>
        new(Guid.NewGuid(), "100", "Cuenta de prueba", type, null, false, active, 0, 0m, 0m);

    private static FixedAssetDepreciationPreviewDto Preview(decimal amount = 75m) =>
        new(Guid.NewGuid(), "EQ1", "Equipo", 1000m, 100m, 12,
            [new(new DateOnly(2026, 2, 1), 1, amount, 925m)], "Estimación");

    [TestMethod]
    public void Draft_UsesExplicitActiveCatalogAccountsAndCalculatedPeriod()
    {
        var expense = Account(AccountType.Expense);
        var accumulated = Account(AccountType.Asset);
        var preview = Preview();
        var draft = FixedAssetAccountingDraft.Build(preview, 1, expense.Id, accumulated.Id, [expense, accumulated]);
        Assert.AreEqual(preview.AssetId, draft.AssetId);
        Assert.AreEqual(75m, draft.Amount);
        Assert.AreEqual(expense.Id, draft.ExpenseAccount.Id);
        Assert.AreEqual(accumulated.Id, draft.AccumulatedAccount.Id);
    }

    [TestMethod]
    public void Draft_RejectsUnknownInactiveWrongTypeOrZero()
    {
        var expense = Account(AccountType.Expense);
        var accumulated = Account(AccountType.Asset);
        var inactive = Account(AccountType.Asset, false);
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingDraft.Build(Preview(), 1, expense.Id, Guid.NewGuid(), [expense, accumulated]));
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingDraft.Build(Preview(), 1, expense.Id, inactive.Id, [expense, inactive]));
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingDraft.Build(Preview(), 1, accumulated.Id, expense.Id, [expense, accumulated]));
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingDraft.Build(Preview(0m), 1, expense.Id, accumulated.Id, [expense, accumulated]));
        Assert.ThrowsExactly<DomainException>(() => FixedAssetAccountingDraft.Build(Preview(), 2, expense.Id, accumulated.Id, [expense, accumulated]));
    }
}
