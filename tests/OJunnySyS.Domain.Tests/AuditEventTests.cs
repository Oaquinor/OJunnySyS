using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class AuditEventTests
{
    [TestMethod]
    public void SecurityEvent_PreservesTenantActorSubjectAndSafeMetadata()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var occurredAt = DateTimeOffset.UtcNow;

        var audit = new TenantAuditEvent(tenantId, actorId, subjectId, AuditAction.SecurityEvent,
            "Identity", "/account/login", "Account", subjectId, occurredAt, "Succeeded", null,
            "LoginSucceeded", "trace-123", null, null);

        Assert.AreEqual(tenantId, audit.TenantId);
        Assert.AreEqual(actorId, audit.ActorUserId);
        Assert.AreEqual(subjectId, audit.SubjectUserId);
        Assert.AreEqual(AuditAction.SecurityEvent, audit.Action);
        Assert.AreEqual("LoginSucceeded", audit.EventCode);
        Assert.IsNull(audit.ChangedValuesJson);
    }

    [TestMethod]
    public void AuditEvent_RejectsInvalidActionAndOversizedValuePayload()
    {
        var tenantId = Guid.NewGuid();
        var id = Guid.NewGuid();

        Assert.ThrowsExactly<DomainException>(() => new TenantAuditEvent(tenantId, null, null,
            (AuditAction)99, "General", null, "Product", id, DateTimeOffset.UtcNow,
            "Committed", null, null, null, null, null));
        Assert.ThrowsExactly<DomainException>(() => new TenantAuditEvent(tenantId, null, null,
            AuditAction.Created, "General", null, "Product", id, DateTimeOffset.UtcNow,
            "Committed", null, null, null, null, new string('x', 8001)));
    }
}
