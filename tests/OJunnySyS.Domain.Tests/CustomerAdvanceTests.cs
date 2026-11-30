using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class CustomerAdvanceTests
{
    [TestMethod]
    public void CustomerAdvance_RequiresCashSessionOnlyForCashAndNormalizesReference()
    {
        var tenant = Guid.NewGuid(); var customer = Guid.NewGuid(); var user = Guid.NewGuid();
        var payment = Guid.NewGuid(); var account = Guid.NewGuid(); var key = Guid.NewGuid();
        var bank = new CustomerAdvance(tenant, customer, "Cliente Prueba", "AC-001", user, key, payment,
            "Transferencia", PaymentMethodType.Transfer, 50m, " TR-1 ", account, null, "main", new DateOnly(2026, 11, 30));
        Assert.AreEqual("TR-1", bank.Reference);
        Assert.AreEqual("MAIN", bank.RegisterCode);
        Assert.ThrowsExactly<DomainException>(() => new CustomerAdvance(tenant, customer, "Cliente Prueba", "AC-002", user,
            Guid.NewGuid(), payment, "Efectivo", PaymentMethodType.Cash, 10m, null, account, null, "MAIN", new DateOnly(2026, 11, 30)));
    }

    [TestMethod]
    public void CustomerAdvanceApplication_RequiresPositiveCentExactAmount()
    {
        Assert.ThrowsExactly<DomainException>(() => new CustomerAdvanceApplication(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), 0m, new DateOnly(2026, 11, 30), Guid.NewGuid(), Guid.NewGuid(), "fingerprint"));
    }
}
