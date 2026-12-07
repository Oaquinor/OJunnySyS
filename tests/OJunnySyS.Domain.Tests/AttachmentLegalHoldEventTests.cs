using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class AttachmentLegalHoldEventTests
{
    [TestMethod]
    public void HoldAndReleaseAreSeparateEventsAndPreserveTheirOwnReasons()
    {
        var tenantId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var heldAt = DateTimeOffset.UtcNow;
        var releasedAt = heldAt.AddDays(2);
        var hash = new string('a', 64);

        var placed = new AttachmentLegalHoldEvent(tenantId, "SupplierInvoice", attachmentId,
            "FAC-001", "factura.pdf", hash, true, "Revisión fiscal abierta", actorId, heldAt, 2);
        var released = new AttachmentLegalHoldEvent(tenantId, "SupplierInvoice", attachmentId,
            "FAC-001", "factura.pdf", hash, false, "La revisión fiscal concluyó", actorId, releasedAt, 3);

        Assert.AreNotEqual(placed.Id, released.Id);
        Assert.AreEqual("Revisión fiscal abierta", placed.Reason);
        Assert.AreEqual("La revisión fiscal concluyó", released.Reason);
        Assert.IsTrue(placed.HoldPlaced);
        Assert.IsFalse(released.HoldPlaced);
        Assert.AreEqual(2, placed.AttachmentRevision);
        Assert.AreEqual(3, released.AttachmentRevision);
    }

    [TestMethod]
    public void EventRejectsUnsupportedAttachmentKindAndMissingReason()
    {
        var tenantId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var hash = new string('b', 64);
        Assert.ThrowsExactly<DomainException>(() => new AttachmentLegalHoldEvent(tenantId, "Other",
            attachmentId, "FAC-001", "factura.pdf", hash, true, "Motivo válido", actorId, now, 2));

        Assert.ThrowsExactly<DomainException>(() => new AttachmentLegalHoldEvent(tenantId, "ExpenseApproval",
            Guid.NewGuid(), "GAS-001", "recibo.pdf", hash, true, " ", actorId, now, 2));
    }
}
