using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Crm;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class CrmTaskTests
{
    [TestMethod]
    public void Reschedule_PreservesOriginAndAllowsRemovingAssignmentAndDueDate()
    {
        var actor = Guid.NewGuid(); var opportunity = Guid.NewGuid(); var occurred = DateTimeOffset.UtcNow.AddDays(-2);
        var task = new CrmActivity(Guid.NewGuid(), Guid.NewGuid(), opportunity, actor,
            CrmActivityKind.Task, "Llamar", null, occurred, occurred.AddDays(1), actor);
        task.RescheduleTask("  Visitar  ", " Nueva agenda ", null, null);
        Assert.AreEqual("Visitar", task.Subject);
        Assert.AreEqual("Nueva agenda", task.Details);
        Assert.AreEqual(occurred, task.OccurredAtUtc);
        Assert.AreEqual(actor, task.CreatedByUserId);
        Assert.AreEqual(opportunity, task.OpportunityId);
        Assert.IsNull(task.AssignedToUserId);
        Assert.IsNull(task.DueAtUtc);
    }

    [TestMethod]
    public void CompletedTasksAndHistoricalNotes_CannotBeRescheduled()
    {
        var task = new CrmActivity(Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(),
            CrmActivityKind.Task, "Llamar", null, DateTimeOffset.UtcNow, null);
        task.Complete(DateTimeOffset.UtcNow);
        Assert.ThrowsExactly<DomainException>(() => task.RescheduleTask("Cambiar", null, null, null));
        Assert.AreEqual("Llamar", task.Subject);
        var note = new CrmActivity(Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(),
            CrmActivityKind.Note, "Historial", null, DateTimeOffset.UtcNow, null);
        Assert.ThrowsExactly<DomainException>(() => note.RescheduleTask("Cambiar", null, null, null));
    }
}
