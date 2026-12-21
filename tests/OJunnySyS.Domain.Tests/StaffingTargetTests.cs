using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class StaffingTargetTests
{
    private static readonly DateOnly Today = new(2026, 12, 21);

    private static StaffingRequest Create(DateOnly? date) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Responsable", date,
            "Cobertura", "Auxiliar", 1, Enum.GetValues<HiringStage>().Take(4)
                .Select(stage => new StageRule(stage, "", 1, false)).ToArray());

    [TestMethod]
    public void OnlyPendingWithPriorDateIsOverdue()
    {
        Assert.IsFalse(Create(null).IsOverdue(Today));
        Assert.IsFalse(Create(Today).IsOverdue(Today));
        Assert.IsFalse(Create(Today.AddDays(1)).IsOverdue(Today));
        Assert.IsTrue(Create(Today.AddDays(-1)).IsOverdue(Today));
    }

    [TestMethod]
    public void DecisionEndsDeadlineAndLocksAssignment()
    {
        foreach (var approved in new[] { false, true })
        {
            var request = Create(Today.AddDays(-1));
            request.Decide(Guid.NewGuid(), approved, "Resolución");
            Assert.IsFalse(request.IsOverdue(Today));
            Assert.ThrowsExactly<DomainException>(() => request.Reassign(Guid.NewGuid(), "Nueva", Today, Today));
        }
    }

    [TestMethod]
    public void CannotBackdateButCanRemoveTarget()
    {
        var request = Create(Today);
        Assert.ThrowsExactly<DomainException>(() => request.Reassign(Guid.NewGuid(), "Nueva", Today.AddDays(-1), Today));
        var owner = Guid.NewGuid();
        request.Reassign(owner, "Nueva", null, Today);
        Assert.AreEqual(owner, request.OwnerId);
        Assert.IsNull(request.RequiredBy);
    }
}
