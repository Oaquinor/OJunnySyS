using System.Security.Claims;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure;
using OJunnySyS.Web.Navigation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class CrmAgendaTests
{
    [TestMethod]
    public void Navigation_uses_CRM_permission_and_not_cash_or_reports()
    {
        static bool Visible(string permission)
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TenantPermissions.ClaimType, permission)], "test"));
            return ModuleNavigationCatalog.Search(user, "agenda comercial").Any(x => x.Item.Href == "/app/crm/agenda");
        }
        Assert.IsTrue(Visible(TenantPermissions.CrmManage));
        Assert.IsFalse(Visible(TenantPermissions.PosUse));
        Assert.IsFalse(Visible(TenantPermissions.ReportsRead));
    }

    [TestMethod]
    public void Boundaries_follow_business_midnight_and_do_not_overlap()
    {
        var clock = new SystemBusinessClock("America/Santo_Domingo");
        var day = new DateOnly(2026, 12, 31);
        var today = CrmAgendaFilter.For(CrmDueWindow.Today, day, clock);
        var late = CrmAgendaFilter.For(CrmDueWindow.Overdue, day, clock);
        var next = CrmAgendaFilter.For(CrmDueWindow.NextSevenDays, day, clock);
        Assert.AreEqual(new DateTimeOffset(2026, 12, 31, 4, 0, 0, TimeSpan.Zero), today.FromUtc);
        Assert.AreEqual(today.FromUtc, late.BeforeUtc);
        Assert.AreEqual(today.BeforeUtc, next.FromUtc);
        Assert.AreEqual(new DateTimeOffset(2027, 1, 8, 4, 0, 0, TimeSpan.Zero), next.BeforeUtc);
        Assert.IsTrue(CrmAgendaFilter.For(CrmDueWindow.Unscheduled, day, clock).Unscheduled);
        Assert.IsFalse(CrmAgendaFilter.For(CrmDueWindow.All, day, clock).Unscheduled);
    }
}
