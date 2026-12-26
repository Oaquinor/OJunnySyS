using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class FixedAssetTests
{
    private static FixedAsset NewAsset(decimal cost = 1000m, decimal residual = 100m, int life = 12) =>
        new(Guid.NewGuid(), "  eq-001 ", "Server", "IT", new DateOnly(2026, 2, 18), cost, residual, life, "Oficina");

    [TestMethod]
    public void Asset_NormalizesCode_AndKeepsTenant()
    {
        var tenant = Guid.NewGuid();
        var asset = new FixedAsset(tenant, " eq-001 ", "Servidor", "IT", new DateOnly(2026, 2, 18), 1000m, 100m, 12, "Oficina");
        Assert.AreEqual("EQ-001", asset.Code);
        Assert.AreEqual(tenant, asset.TenantId);
    }

    [TestMethod]
    public void StraightLinePreview_StartsAtAcquisitionMonth_AndEndsAtResidual()
    {
        var periods = NewAsset().PreviewMonthlyDepreciation();
        Assert.AreEqual(12, periods.Count);
        Assert.AreEqual(new DateOnly(2026, 2, 1), periods[0].PeriodStart);
        Assert.AreEqual(900m, periods.Sum(x => x.DepreciationAmount));
        Assert.AreEqual(100m, periods[^1].ClosingBookValue);
    }

    [TestMethod]
    public void StraightLinePreview_AdjustsFinalPeriodForRounding()
    {
        var periods = NewAsset(cost: 1000m, residual: 0m, life: 7).PreviewMonthlyDepreciation();
        Assert.AreEqual(1000m, periods.Sum(x => x.DepreciationAmount));
        Assert.AreEqual(0m, periods[^1].ClosingBookValue);
        Assert.IsTrue(periods[^1].DepreciationAmount > 142m);
    }

    [TestMethod]
    public void Constructor_RejectsInvalidFinancialValuesAndLife()
    {
        Assert.ThrowsException<DomainException>(() => NewAsset(cost: 0m));
        Assert.ThrowsException<DomainException>(() => NewAsset(cost: 100m, residual: 101m));
        Assert.ThrowsException<DomainException>(() => NewAsset(life: 0));
        Assert.ThrowsException<DomainException>(() => new FixedAsset(Guid.NewGuid(), "A", "Equipo", "IT",
            new DateOnly(2026, 1, 1), 1.001m, 0m, 1, "Oficina"));
    }

    [TestMethod]
    public void Revise_RejectsStaleRevision_AndBumpsRevisionOnSuccess()
    {
        var asset = NewAsset();
        asset.Revise("EQ-002", "Servidor", "IT", new DateOnly(2026, 2, 18), 1000m, 100m, 12,
            "Oficina", null, expectedRevision: 0);
        Assert.AreEqual(1L, asset.Revision);
        Assert.ThrowsException<ConcurrencyConflictException>(() =>
            asset.Revise("EQ-003", "Servidor", "IT", new DateOnly(2026, 2, 18), 1000m, 100m, 12,
                "Oficina", null, expectedRevision: 0));
    }

    [TestMethod]
    public void Deactivation_IsReversibleAndRevisioned()
    {
        var asset = NewAsset();
        asset.SetActive(false, 0);
        Assert.IsFalse(asset.IsActive);
        Assert.AreEqual(1L, asset.Revision);
        asset.SetActive(true, 1);
        Assert.IsTrue(asset.IsActive);
    }
}
