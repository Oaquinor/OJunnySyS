using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class PurchaseRequestTests
{
    [TestMethod]
    public void Request_requires_submission_and_approval_before_conversion()
    {
        var request = CreateRequest();
        var orderId = Guid.NewGuid();

        Assert.Throws<DomainException>(() => request.MarkConverted(orderId, 0));
        request.Submit(0);
        request.Approve(Guid.NewGuid(), "Prioridad alta", 1, DateTimeOffset.UtcNow);
        request.MarkConverted(orderId, 2);

        Assert.AreEqual(PurchaseRequestStatus.ConvertedToOrder, request.Status);
        Assert.AreEqual(orderId, request.PurchaseOrderId);
        Assert.AreEqual(3, request.Revision);
        Assert.Throws<DomainException>(() => request.MarkConverted(Guid.NewGuid(), 3));
    }

    [TestMethod]
    public void Request_preserves_decision_and_rejection_requires_reason()
    {
        var request = CreateRequest();
        var actorId = Guid.NewGuid();
        var decidedAt = DateTimeOffset.UtcNow;
        request.Submit(0);

        Assert.Throws<DomainException>(() => request.Reject(actorId, " ", 1, decidedAt));
        request.Reject(actorId, "Presupuesto no aprobado", 1, decidedAt);

        Assert.AreEqual(PurchaseRequestStatus.Rejected, request.Status);
        Assert.AreEqual(actorId, request.DecidedByUserId);
        Assert.AreEqual("Presupuesto no aprobado", request.DecisionNote);
        Assert.AreEqual(decidedAt, request.DecidedAtUtc);
        Assert.Throws<DomainException>(() => request.MarkConverted(Guid.NewGuid(), request.Revision));
    }

    [TestMethod]
    public void Request_rejects_stale_revision_and_cross_tenant_lines()
    {
        var request = CreateRequest();
        request.Submit(0);

        Assert.Throws<ConcurrencyConflictException>(() => request.Approve(Guid.NewGuid(), null, 0, DateTimeOffset.UtcNow));
        Assert.Throws<DomainException>(() => new PurchaseRequest(Guid.NewGuid(), "SOL-2", Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.Today), null,
            [new PurchaseRequestLine(Guid.NewGuid(), Guid.NewGuid(), "SKU-1", "Artículo", 1)]));
    }

    private static PurchaseRequest CreateRequest()
    {
        var tenantId = Guid.NewGuid();
        return new PurchaseRequest(tenantId, "SOL-20261128-0001", Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 12, 15), "Reposición de inventario",
            [new PurchaseRequestLine(tenantId, Guid.NewGuid(), "SKU-1", "Artículo", 3, 25m)]);
    }
}
