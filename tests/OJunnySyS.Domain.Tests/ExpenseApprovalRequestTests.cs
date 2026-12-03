using System.Text;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ExpenseApprovalRequestTests
{
    [TestMethod]
    public void Requester_cannot_approve_or_reject_own_expense()
    {
        var request = NewRequest(out var requester);
        Assert.Throws<DomainException>(() => request.Approve(requester, null, 0, DateTimeOffset.UtcNow));
        Assert.Throws<DomainException>(() => request.Reject(requester, "No aprobado", 0, DateTimeOffset.UtcNow));
        Assert.AreEqual(ExpenseApprovalStatus.PendingApproval, request.Status);
    }

    [TestMethod]
    public void Approval_is_revisioned_and_does_not_mark_request_paid()
    {
        var request = NewRequest(out _);
        request.Approve(Guid.NewGuid(), "Validado", 0, DateTimeOffset.UtcNow);
        Assert.AreEqual(ExpenseApprovalStatus.Approved, request.Status);
        Assert.AreEqual(1L, request.Revision);
        Assert.IsNull(request.ExpenseId);
        Assert.Throws<DomainException>(() => request.Approve(Guid.NewGuid(), null, 1, DateTimeOffset.UtcNow));
        Assert.Throws<ConcurrencyConflictException>(() => request.Reject(Guid.NewGuid(), "Duplicado", 0, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Rejection_requires_a_reason_and_can_only_happen_once()
    {
        var request = NewRequest(out _);
        Assert.Throws<DomainException>(() => request.Reject(Guid.NewGuid(), "  ", 0, DateTimeOffset.UtcNow));
        request.Reject(Guid.NewGuid(), "Falta comprobante", 0, DateTimeOffset.UtcNow);
        Assert.AreEqual(ExpenseApprovalStatus.Rejected, request.Status);
        Assert.AreEqual("Falta comprobante", request.DecisionNote);
    }

    [TestMethod]
    public void Approval_evidence_is_signature_checked_deduplicated_and_limited_to_five_files()
    {
        var request = NewRequest(out var requester);
        var pdf = "%PDF-1.7 evidence"u8.ToArray();
        var first = request.AddAttachment(requester, "../recibo.pdf", "application/pdf", pdf);
        Assert.AreEqual("recibo.pdf", first.FileName);
        Assert.AreEqual(PrivateAttachmentFile.ComputeSha256(pdf), first.Sha256);
        Assert.AreSame(first, request.AddAttachment(requester, "duplicado.pdf", "application/pdf", pdf));
        Assert.Throws<DomainException>(() => request.AddAttachment(requester, "tipo-incorrecto.png", "image/png", pdf));
        for (var index = 1; index < 5; index++)
            request.AddAttachment(requester, $"evidencia-{index}.pdf", "application/pdf", Encoding.UTF8.GetBytes($"%PDF-1.{index}"));
        Assert.AreEqual(5, request.Attachments.Count);
        Assert.Throws<DomainException>(() => request.AddAttachment(requester, "sexto.pdf", "application/pdf", "%PDF-2.0"u8.ToArray()));
        Assert.Throws<DomainException>(() => request.AddAttachment(requester, "falso.pdf", "application/pdf", [0x89, 0x50, 0x4E, 0x47]));
    }

    [TestMethod]
    public void Rejected_or_cancelled_request_cannot_accept_more_evidence()
    {
        var rejected = NewRequest(out var requester);
        rejected.Reject(Guid.NewGuid(), "No procede", 0, DateTimeOffset.UtcNow);
        Assert.Throws<DomainException>(() => rejected.AddAttachment(requester, "recibo.pdf", "application/pdf", "%PDF-1.0"u8.ToArray()));
        var cancelled = NewRequest(out var owner);
        cancelled.Cancel(owner, 0);
        Assert.Throws<DomainException>(() => cancelled.AddAttachment(owner, "recibo.pdf", "application/pdf", "%PDF-1.0"u8.ToArray()));
    }

    private static ExpenseApprovalRequest NewRequest(out Guid requester)
    {
        requester = Guid.NewGuid();
        return new ExpenseApprovalRequest(Guid.NewGuid(), "SG-20261203-00001", requester,
            new DateOnly(2026, 12, 3), "Servicio de internet", null, null, null, null, 0m,
            1200m, Guid.NewGuid(), "6100", "Gastos operativos", null, null, null, "Servicio mensual");
    }
}
