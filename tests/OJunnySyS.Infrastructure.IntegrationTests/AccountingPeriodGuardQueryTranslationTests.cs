using Microsoft.EntityFrameworkCore;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class AccountingPeriodGuardQueryTranslationTests
{
    [TestMethod]
    public void Closed_period_check_is_tenant_scoped_and_tenant_lock_uses_for_update()
    {
        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseMySQL("Server=localhost;Database=ojunnysys_translation_only;User=root;")
            .Options;
        var tenantId = Guid.NewGuid();
        using var db = new StoreDbContext(options) { CurrentTenantId = tenantId };

        var periodsSql = db.QueryClosedAccountingPeriods(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1)).ToQueryString();
        var tenantLockSql = db.QueryTenantLock(tenantId).Take(1).ToQueryString();

        StringAssert.Contains(periodsSql, "AccountingPeriodControls");
        StringAssert.Contains(periodsSql, "IsClosed");
        StringAssert.Contains(periodsSql, "TenantId");
        StringAssert.Contains(tenantLockSql, "FOR UPDATE");
        StringAssert.Contains(tenantLockSql, tenantId.ToString());
    }
}
