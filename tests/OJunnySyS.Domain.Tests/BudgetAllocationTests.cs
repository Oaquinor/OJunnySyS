using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class BudgetAllocationTests
{
    [TestMethod]
    public void Allocation_RequiresFirstOfMonthAndPositiveMoneyWithTwoDecimals()
    {
        var tenantId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var period = new DateOnly(2026, 12, 1);

        var allocation = new BudgetAllocation(tenantId, period, accountId, "6000", "Gastos operativos", 12500.50m);

        Assert.AreEqual(period, allocation.PeriodStart);
        Assert.AreEqual("COMPANY", allocation.ScopeKey);
        Assert.ThrowsExactly<DomainException>(() => new BudgetAllocation(tenantId, new DateOnly(2026, 12, 2), accountId, "6000", "Gastos operativos", 100m));
        Assert.ThrowsExactly<DomainException>(() => new BudgetAllocation(tenantId, period, accountId, "6000", "Gastos operativos", 0m));
        Assert.ThrowsExactly<DomainException>(() => new BudgetAllocation(tenantId, period, accountId, "6000", "Gastos operativos", 12.345m));
    }

    [TestMethod]
    public void Allocation_RevisionUsesOptimisticConcurrency()
    {
        var allocation = new BudgetAllocation(Guid.NewGuid(), new DateOnly(2026, 12, 1), Guid.NewGuid(), "6000", "Gastos operativos", 100m);

        allocation.Revise(110.25m, 0);

        Assert.AreEqual(110.25m, allocation.PlannedAmount);
        Assert.AreEqual(1L, allocation.Revision);
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => allocation.Revise(120m, 0));
    }

    [TestMethod]
    public void Allocation_UsesDistinctScopeKeyForCompanyAndCostCenterBudgets()
    {
        var tenantId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var centerId = Guid.NewGuid();
        var period = new DateOnly(2026, 12, 1);

        var company = new BudgetAllocation(tenantId, period, accountId, "6000", "Gastos", 100m);
        var center = new BudgetAllocation(tenantId, period, accountId, "6000", "Gastos", 100m, centerId, "SUC-1", "Sucursal 1");

        Assert.AreEqual("COMPANY", company.ScopeKey);
        Assert.AreEqual(centerId.ToString("N"), center.ScopeKey);
    }
}
