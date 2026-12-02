using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class RecurringExpenseTests
{
    [TestMethod]
    public void Monthly_schedule_keeps_anchor_day_when_month_is_short()
    {
        var schedule = NewSchedule(new DateOnly(2026, 1, 31));
        schedule.Advance();
        Assert.AreEqual(new DateOnly(2026, 2, 28), schedule.NextDueOn);
        schedule.Advance();
        Assert.AreEqual(new DateOnly(2026, 3, 31), schedule.NextDueOn);
    }

    [TestMethod]
    public void Schedule_ends_after_advancing_past_end_date()
    {
        var schedule = new RecurringExpenseSchedule(Guid.NewGuid(), "Internet oficina", "Servicio mensual",
            null, null, 1500m, Guid.NewGuid(), Guid.NewGuid(), null, ExpenseRecurrence.Monthly,
            new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28));
        schedule.Advance();
        Assert.AreEqual(new DateOnly(2026, 2, 28), schedule.NextDueOn);
        Assert.IsTrue(schedule.IsActive);
        schedule.Advance();
        Assert.AreEqual(new DateOnly(2026, 3, 31), schedule.NextDueOn);
        Assert.IsFalse(schedule.IsActive);
    }

    [TestMethod]
    public void Occurrence_must_be_resolved_only_once_and_paid_occurrence_requires_expense()
    {
        var occurrence = new RecurringExpenseOccurrence(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 31));
        Assert.Throws<DomainException>(() => occurrence.Resolve("paid"));
        Assert.IsTrue(occurrence.IsPending);
        occurrence.Resolve("paid", Guid.NewGuid());
        Assert.IsFalse(occurrence.IsPending);
        Assert.Throws<DomainException>(() => occurrence.Resolve("skipped"));
    }

    [TestMethod]
    public void Schedule_update_requires_revision_and_keeps_start_date_immutable()
    {
        var schedule = NewSchedule(new DateOnly(2026, 1, 31));
        schedule.Update(1, "Internet oficina", "Servicio actualizado", null, null, 1750m,
            Guid.NewGuid(), Guid.NewGuid(), null, ExpenseRecurrence.Quarterly, new DateOnly(2026, 1, 31), null);
        Assert.AreEqual(2, schedule.Revision);
        Assert.AreEqual(1750m, schedule.Subtotal);
        Assert.AreEqual(new DateOnly(2026, 1, 31), schedule.NextDueOn);
        Assert.Throws<ConcurrencyConflictException>(() => schedule.SetActive(false, 1));
        Assert.Throws<DomainException>(() => schedule.Update(2, "Internet oficina", "Servicio actualizado", null, null, 1750m,
            Guid.NewGuid(), Guid.NewGuid(), null, ExpenseRecurrence.Quarterly, new DateOnly(2026, 2, 1), null));
    }

    private static RecurringExpenseSchedule NewSchedule(DateOnly start) => new(Guid.NewGuid(), "Internet oficina",
        "Servicio mensual", null, null, 1500m, Guid.NewGuid(), Guid.NewGuid(), null, ExpenseRecurrence.Monthly,
        start, null);
}
