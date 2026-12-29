using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class StaffingApprovalTests
{
    private static StaffingRequest Create(bool sequential = true) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Responsable", null,
            "Cobertura del área", "Auxiliar", 2, Enum.GetValues<HiringStage>().Take(4)
                .Select(stage => new StageRule(stage, "", 5, false)).ToArray(), sequential);

    [TestMethod]
    public void NewRequestNeedsTwoDifferentApproversBeforeCreatingVacancy()
    {
        var request = Create();
        var hr = Guid.NewGuid();
        Assert.ThrowsExactly<DomainException>(() => request.Decide(hr, true, "Aprobada"));
        Assert.IsNull(request.VacancyId);
        request.ApproveManager(request.OwnerId, "Necesidad confirmada");
        Assert.AreEqual(StaffingStatus.Pendiente, request.Status);
        Assert.IsNull(request.VacancyId);
        Assert.AreEqual(request.OwnerId, request.ManagerApprovedBy);
        Assert.IsNotNull(request.ManagerApprovedAtUtc);
        Assert.ThrowsExactly<DomainException>(() => request.Decide(request.OwnerId, true, "Segunda aprobación"));
        var vacancy = request.Decide(hr, true, "Presupuesto revisado");
        Assert.IsNotNull(vacancy);
        Assert.AreEqual(2, vacancy.Slots);
        Assert.AreEqual(vacancy.Id, request.VacancyId);
        Assert.AreEqual(hr, request.DecidedBy);
        Assert.AreEqual(StaffingStatus.Aprobada, request.Status);
        Assert.ThrowsExactly<DomainException>(() => request.Decide(hr, true, "Reintento"));
    }

    [TestMethod]
    public void OnlyAssignedOwnerCanApproveAndEmptyReasonDoesNotMutate()
    {
        var request = Create();
        Assert.ThrowsExactly<DomainException>(() => request.ApproveManager(Guid.NewGuid(), "Confirmada"));
        Assert.ThrowsExactly<DomainException>(() => request.ApproveManager(request.OwnerId, "  "));
        Assert.IsNull(request.ManagerApprovedBy);
        Assert.IsNull(request.ManagerApprovedAtUtc);
        request.ApproveManager(request.OwnerId, "Confirmada");
        Assert.ThrowsExactly<DomainException>(() => request.ApproveManager(request.OwnerId, "Reintento"));
        Assert.AreEqual("Confirmada", request.ManagerDecision);
    }

    [TestMethod]
    public void ReassignmentInvalidatesPreviousOwnerApprovalButDateEditDoesNot()
    {
        var request = Create();
        var today = new DateOnly(2026, 12, 28);
        request.ApproveManager(request.OwnerId, "Confirmada");
        request.Reassign(request.OwnerId, "Responsable", today, today);
        Assert.IsNotNull(request.ManagerApprovedBy);
        var replacement = Guid.NewGuid();
        request.Reassign(replacement, "Otro responsable", today, today);
        Assert.IsNull(request.ManagerApprovedBy);
        Assert.IsNull(request.ManagerDecision);
        Assert.IsNull(request.ManagerApprovedAtUtc);
        Assert.ThrowsExactly<DomainException>(() => request.Decide(Guid.NewGuid(), true, "Aprobada"));
        request.ApproveManager(replacement, "Revisión actualizada");
        Assert.IsNotNull(request.Decide(Guid.NewGuid(), true, "Aprobada"));
    }

    [TestMethod]
    public void RejectionDoesNotOpenVacancyAndCannotBeApprovedLater()
    {
        foreach (var ownerApproved in new[] { false, true })
        {
            var request = Create();
            if (ownerApproved) request.ApproveManager(request.OwnerId, "Necesidad confirmada");
            Assert.IsNull(request.Decide(Guid.NewGuid(), false, "No autorizada"));
            Assert.AreEqual(StaffingStatus.Rechazada, request.Status);
            Assert.IsNull(request.VacancyId);
            Assert.ThrowsExactly<DomainException>(() => request.ApproveManager(request.OwnerId, "Reintento"));
        }
    }

    [TestMethod]
    public void ExistingRequestsRetainSingleApprovalCompatibility()
    {
        var request = Create(false);
        Assert.ThrowsExactly<DomainException>(() => request.ApproveManager(request.OwnerId, "No aplica"));
        Assert.IsNotNull(request.Decide(Guid.NewGuid(), true, "Aprobación histórica"));
    }
}
