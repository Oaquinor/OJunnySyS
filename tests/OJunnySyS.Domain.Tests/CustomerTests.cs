using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class CustomerTests
{
    [TestMethod]
    public void BusinessDetails_AreNormalizedAndStoredForBilling()
    {
        var customer = new Customer(Guid.NewGuid(), " Ana ", " Pérez ", "ANA@example.test", "809-555-0101", "  Comercial SRL ",
            "  101-12345-6 ", " Calle 1, #5 ", " Santo Domingo ", " Distrito Nacional ", " 10101 ", " Cliente preferencial ");

        Assert.AreEqual("ana@example.test", customer.Email);
        Assert.AreEqual("Comercial SRL", customer.Company);
        Assert.AreEqual("101-12345-6", customer.TaxIdentifier);
        Assert.AreEqual("Calle 1, #5", customer.BillingAddress);
        Assert.AreEqual("Santo Domingo", customer.City);
        Assert.AreEqual("Distrito Nacional", customer.Province);
        Assert.AreEqual("10101", customer.PostalCode);
        Assert.AreEqual("Cliente preferencial", customer.Notes);
    }

    [TestMethod]
    public void BusinessDetails_RejectValuesBeyondPersistedLimits()
    {
        var customer = new Customer(Guid.NewGuid(), "Ana", "Pérez", "ana@example.test", "8095550101");
        Assert.Throws<DomainException>(() => customer.UpdateContact("Ana", "Pérez", "ana@example.test", "8095550101", null,
            billingAddress: new string('a', 241)));
        Assert.Throws<DomainException>(() => customer.UpdateContact("Ana", "Pérez", "ana@example.test", "8095550101", null,
            notes: new string('n', 1001)));
    }
}
