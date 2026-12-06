using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class AccountingPeriodControlTests
{
    [TestMethod]
    public void Closed_period_requires_reason_and_rejects_stale_reopen()
    {
        var actorId = Guid.NewGuid();
        var period = new AccountingPeriodControl(Guid.NewGuid(), new DateOnly(2026, 11, 1), actorId,
            "Cierre conciliado por contabilidad", DateTimeOffset.UtcNow);

        Assert.IsTrue(period.IsClosed);
        Assert.ThrowsExactly<DomainException>(() => period.Reopen(actorId, "cambio", 0, DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => period.Reopen(actorId, "Ajuste aprobado por gerencia", 1, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Reopen_and_reclose_preserve_auditable_reason_and_revision()
    {
        var actorId = Guid.NewGuid();
        var period = new AccountingPeriodControl(Guid.NewGuid(), new DateOnly(2026, 11, 1), actorId,
            "Cierre conciliado por contabilidad", DateTimeOffset.UtcNow);

        period.Reopen(actorId, "Corrección de asiento de proveedor", 0, DateTimeOffset.UtcNow);
        Assert.IsFalse(period.IsClosed);
        Assert.AreEqual("Corrección de asiento de proveedor", period.ReopenReason);
        Assert.AreEqual(1L, period.Revision);

        period.Close(actorId, "Ajuste revisado y conciliado", 1, DateTimeOffset.UtcNow);
        Assert.IsTrue(period.IsClosed);
        Assert.AreEqual("Ajuste revisado y conciliado", period.CloseReason);
        Assert.AreEqual("Corrección de asiento de proveedor", period.ReopenReason);
        Assert.AreEqual(2L, period.Revision);
    }

    [TestMethod]
    public void Period_and_actor_must_be_valid()
    {
        Assert.ThrowsExactly<DomainException>(() => new AccountingPeriodControl(Guid.NewGuid(), new DateOnly(2026, 11, 2), Guid.NewGuid(),
            "Cierre conciliado por contabilidad", DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<DomainException>(() => new AccountingPeriodControl(Guid.NewGuid(), new DateOnly(2026, 11, 1), Guid.Empty,
            "Cierre conciliado por contabilidad", DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<DomainException>(() => new AccountingPeriodControl(Guid.NewGuid(), new DateOnly(2026, 11, 1), Guid.NewGuid(),
            "corto", DateTimeOffset.UtcNow));
    }
}
