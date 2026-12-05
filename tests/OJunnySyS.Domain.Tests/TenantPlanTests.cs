using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class TenantPlanTests
{
    [TestMethod]
    public void Normalizes_plan_code_and_currency_and_round_trips_monthly_price()
    {
        var plan = new TenantPlan("  POS-PRO ", "  POS profesional ", 1499.95m, "dop");

        Assert.AreEqual("pos-pro", plan.Code);
        Assert.AreEqual("POS profesional", plan.Name);
        Assert.AreEqual(1499.95m, plan.MonthlyPrice);
        Assert.AreEqual("DOP", plan.CurrencyCode);
        Assert.IsTrue(plan.IsAvailable);
    }

    [TestMethod]
    public void Rejects_invalid_plan_code_price_name_and_currency()
    {
        Assert.Throws<DomainException>(() => new TenantPlan("plan pro", "Plan", 0m, "DOP"));
        Assert.Throws<DomainException>(() => new TenantPlan("plan", "Plan", -0.01m, "DOP"));
        Assert.Throws<DomainException>(() => new TenantPlan("plan", "Plan", 1.001m, "DOP"));
        Assert.Throws<DomainException>(() => new TenantPlan("plan", " ", 0m, "DOP"));
        Assert.Throws<DomainException>(() => new TenantPlan("plan", "Plan", 0m, "US"));
    }

    [TestMethod]
    public void Can_disable_plan_for_future_assignments_without_losing_its_price()
    {
        var plan = new TenantPlan("basic", "Básico", 0m, "DOP");

        plan.Update("Básico", 250m, "USD", false);

        Assert.IsFalse(plan.IsAvailable);
        Assert.AreEqual(250m, plan.MonthlyPrice);
        Assert.AreEqual("USD", plan.CurrencyCode);
    }

    [TestMethod]
    public void Validates_optional_capacity_limits_and_preserves_them_when_updating_price()
    {
        var plan = new TenantPlan("team", "Equipo", 500m, "DOP", maxUsers: 5, maxProducts: 200);

        plan.Update("Equipo", 600m, "DOP", true);

        Assert.AreEqual(5, plan.MaxUsers);
        Assert.AreEqual(200, plan.MaxProducts);
        Assert.Throws<DomainException>(() => plan.Update("Equipo", 600m, "DOP", true, 0, null));
        Assert.Throws<DomainException>(() => plan.Update("Equipo", 600m, "DOP", true, null, 10000001));
    }
}
