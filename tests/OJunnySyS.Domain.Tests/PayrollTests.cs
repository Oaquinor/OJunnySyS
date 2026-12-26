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
}
