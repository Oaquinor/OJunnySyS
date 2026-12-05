using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class TenantPlanTests
{
    [TestMethod]
    public void Activates_tenant_with_normalized_plan_code_and_ends_trial()
    {
        var tenant = CreateTenant();

        tenant.Activate("  Pro-2026  ");

        Assert.AreEqual("pro-2026", tenant.PlanCode);
        Assert.AreEqual(TenantStatus.Active, tenant.Status);
        Assert.IsNull(tenant.TrialEndsAtUtc);
    }

    [TestMethod]
    public void Rejects_plan_codes_that_do_not_match_the_catalog_code_format()
    {
        var tenant = CreateTenant();

        Assert.Throws<DomainException>(() => tenant.Activate("two words"));
        Assert.Throws<DomainException>(() => tenant.Activate(new string('a', 41)));
    }

    private static Tenant CreateTenant() => new("Demo", "demo", "owner@example.test", "America/Santo_Domingo");
}
