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

    private static ExpenseApprovalRequest NewRequest(out Guid requester)
    {
        requester = Guid.NewGuid();
        return new ExpenseApprovalRequest(Guid.NewGuid(), "SG-20261203-00001", requester,
            new DateOnly(2026, 12, 3), "Servicio de internet", null, null, null, null, 0m,
            1200m, Guid.NewGuid(), "6100", "Gastos operativos", null, null, null, "Servicio mensual");
    }
}
