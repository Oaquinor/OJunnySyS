using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PlatformAuditIntegrationTests
{
    [TestMethod]
    public async Task PlatformAudit_IsGlobalAndAppendOnly()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var actorId = Guid.NewGuid();
        var auditId = Guid.NewGuid();

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.PlatformAuditEvents.Add(new PlatformAuditEvent(actorId, "platform.billing.read", "PlatformBilling",
                DateTimeOffset.UtcNow, Guid.NewGuid().ToString("N")));
            await db.SaveChangesAsync();
            auditId = await db.PlatformAuditEvents.Where(x => x.ActorUserId == actorId).Select(x => x.Id).SingleAsync();
        }

        await using (var tenantScopedDb = new StoreDbContext(options) { CurrentTenantId = Guid.NewGuid() })
        {
            var auditEvent = await tenantScopedDb.PlatformAuditEvents.SingleAsync(x => x.Id == auditId);
            Assert.AreEqual("platform.billing.read", auditEvent.EventCode);
            Assert.AreEqual("PlatformBilling", auditEvent.ResourceType);
            Assert.AreEqual(actorId, auditEvent.ActorUserId);
            Assert.IsNull(auditEvent.UpdatedAtUtc);

            tenantScopedDb.PlatformAuditEvents.Remove(auditEvent);
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => tenantScopedDb.SaveChangesAsync());
        }
    }
}
