using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class CustomerContactTests
{
    [TestMethod]
    public void Constructor_NormalizesFieldsAndAcceptsPrimaryContact()
    {
        var contact = new CustomerContact(Guid.NewGuid(), Guid.NewGuid(), " Ana Pérez ", " Finanzas ", "ANA@EXAMPLE.COM ", " 809-555-0101 ", true);

        Assert.AreEqual("Ana Pérez", contact.Name);
        Assert.AreEqual("Finanzas", contact.Role);
        Assert.AreEqual("ana@example.com", contact.Email);
        Assert.IsTrue(contact.IsActive);
        Assert.IsTrue(contact.IsPrimary);
    }

    [TestMethod]
    public void Constructor_RejectsInvalidRequiredData()
    {
        Assert.Throws<DomainException>(() => new CustomerContact(Guid.NewGuid(), Guid.NewGuid(), "", null, "a@example.com", null, false));
        Assert.Throws<DomainException>(() => new CustomerContact(Guid.NewGuid(), Guid.NewGuid(), "Contacto", null, "sin-correo", null, false));
    }

    [TestMethod]
    public void Deactivate_ClearsPrimaryAndAdvancesRevision()
    {
        var contact = new CustomerContact(Guid.NewGuid(), Guid.NewGuid(), "Ana", null, null, null, true);

        contact.Deactivate();

        Assert.IsFalse(contact.IsActive);
        Assert.IsFalse(contact.IsPrimary);
        Assert.AreEqual(2L, contact.Revision);
    }
}
