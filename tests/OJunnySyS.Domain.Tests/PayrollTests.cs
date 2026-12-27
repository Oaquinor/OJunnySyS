using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.HumanResources;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class PayrollTests
{
    [TestMethod]
    public void Accrual_calculates_manual_non_fiscal_adjustments_without_inventing_deductions()
    {
        var tenant = Guid.NewGuid();
        var employee = new PayrollEmployee(tenant, "emp-01", "Ana Ejemplo", 2_500m);
        var period = new PayrollAccrual(employee, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15),
            10, 1_000m, 200m, Guid.NewGuid());

        Assert.AreEqual(25_000m, period.DailyRate * period.Days);
        Assert.AreEqual(26_000m, period.Gross);
        Assert.AreEqual(25_800m, period.Net);
        Assert.AreEqual(PayrollStage.Calculated, period.Stage);
        Assert.AreEqual(tenant, period.TenantId);
    }

    [TestMethod]
    public void Accrual_rejects_invalid_period_days_and_non_positive_net()
    {
        var employee = new PayrollEmployee(Guid.NewGuid(), "EMP-02", "Persona Ejemplo", 100m);
        var from = new DateOnly(2026, 12, 1);
        var to = new DateOnly(2026, 12, 10);
        var actor = Guid.NewGuid();

        Assert.Throws<DomainException>(() => new PayrollAccrual(employee, from, to, 11, 0m, 0m, actor));
        Assert.Throws<DomainException>(() => new PayrollAccrual(employee, from, to, 1, 0m, 100m, actor));
        Assert.Throws<DomainException>(() => new PayrollAccrual(employee, from, to, 1, 0m, 0.001m, actor));
    }

    [TestMethod]
    public void Accrual_requires_review_before_posting_and_records_the_review_actor()
    {
        var employee = new PayrollEmployee(Guid.NewGuid(), "EMP-03", "Persona Ejemplo", 100m);
        var period = new PayrollAccrual(employee, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10),
            5, 0m, 0m, Guid.NewGuid());
        var reviewer = Guid.NewGuid();
        var reviewedAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        Assert.Throws<DomainException>(() => period.Post(Guid.NewGuid()));

        period.Review(reviewer, reviewedAt);

        Assert.AreEqual(PayrollStage.Reviewed, period.Stage);
        Assert.AreEqual(reviewer, period.ReviewedBy);
        Assert.AreEqual(reviewedAt, period.ReviewedAt);

        var journal = Guid.NewGuid();
        period.Post(journal);

        Assert.AreEqual(PayrollStage.Posted, period.Stage);
        Assert.AreEqual(journal, period.JournalId);
        Assert.Throws<DomainException>(() => period.Post(Guid.NewGuid()));
    }
    [TestMethod]
    public void Itemized_adjustments_are_added_once_to_legacy_aggregates_and_frozen_on_review()
    {
        var employee = new PayrollEmployee(Guid.NewGuid(), "EMP-04", "Persona Ejemplo", 100m);
        var period = new PayrollAccrual(employee, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10),
            5, 25m, 20m, Guid.NewGuid());

        period.AddAdjustment(PayrollAdjustmentType.Earning, "Turno extra", 10m);
        period.AddAdjustment(PayrollAdjustmentType.Deduction, "Anticipo manual", 5m);

        Assert.AreEqual(535m, period.Gross);
        Assert.AreEqual(25m, period.TotalDeduction);
        Assert.AreEqual(510m, period.Net);
        Assert.AreEqual(2, period.Adjustments.Count);
        Assert.AreEqual(25m, period.Bonus, "El campo histórico sigue separado, no se copia a las líneas.");
        Assert.AreEqual(20m, period.Deduction, "La deducción histórica no se duplica en el desglose.");

        period.Review(Guid.NewGuid(), DateTimeOffset.UtcNow);
        Assert.Throws<DomainException>(() => period.AddAdjustment(PayrollAdjustmentType.Earning, "Otro", 1m));
    }

    [TestMethod]
    public void DraftCorrection_PreservesIdentityAndRejectsStaleOrReviewedChanges()
    {
        var employee = new PayrollEmployee(Guid.NewGuid(), "EMP-EDIT", "Persona Ejemplo", 100m);
        var period = new PayrollAccrual(employee, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10),
            5, 0m, 0m, Guid.NewGuid());
        var identity = period.Id;
        var stale = period.DraftToken();
        var revised = new PayrollAccrual(employee, new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 10),
            6, 10m, 5m, Guid.NewGuid());
        revised.AddAdjustment(PayrollAdjustmentType.Earning, "Turno extra", 10m);
        period.ReplaceDraft(revised, stale);
        Assert.AreEqual(identity, period.Id);
        Assert.AreEqual(615m, period.Net);
        Assert.AreEqual(identity, period.Adjustments.Single().PayrollAccrualId);
        Assert.Throws<ConcurrencyConflictException>(() => period.ReplaceDraft(revised, stale));
        period.Review(Guid.NewGuid(), DateTimeOffset.UtcNow);
        Assert.Throws<ConcurrencyConflictException>(() => period.ReplaceDraft(revised, period.DraftToken()));
        Assert.IsNull(period.JournalId);
    }

    [TestMethod]
    public void Itemized_adjustments_reject_invalid_amount_description_and_net()
    {
        var employee = new PayrollEmployee(Guid.NewGuid(), "EMP-05", "Persona Ejemplo", 10m);
        var period = new PayrollAccrual(employee, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2),
            1, 0m, 0m, Guid.NewGuid());

        Assert.Throws<DomainException>(() => period.AddAdjustment(PayrollAdjustmentType.Earning, "x", 1m));
        Assert.Throws<DomainException>(() => period.AddAdjustment(PayrollAdjustmentType.Deduction, "Anticipo", 10m));
        Assert.Throws<DomainException>(() => period.AddAdjustment(PayrollAdjustmentType.Earning, "Turno extra", 0m));
        Assert.AreEqual(0, period.Adjustments.Count);
        Assert.AreEqual(10m, period.Net);
    }
}
