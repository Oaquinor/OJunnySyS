using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class SupplierTests
{
    [TestMethod]
    public void Supplier_can_be_deactivated_and_reactivated_without_losing_revision_history()
    {
        var supplier = new Supplier(Guid.NewGuid(), "Distribuidora Central", "101-12345-6", "ventas@example.com", "809-555-0100");
        var createdRevision = supplier.Revision;

        supplier.Deactivate();
        Assert.IsFalse(supplier.IsActive);
        Assert.AreEqual(createdRevision + 1, supplier.Revision);

        supplier.Activate();
        Assert.IsTrue(supplier.IsActive);
        Assert.AreEqual(createdRevision + 2, supplier.Revision);
    }

    [TestMethod]
    public void Repeated_supplier_status_changes_are_idempotent()
    {
        var supplier = new Supplier(Guid.NewGuid(), "Proveedor de prueba", null, "", "");
        var revision = supplier.Revision;

        supplier.Activate();
        Assert.AreEqual(revision, supplier.Revision);

        supplier.Deactivate();
        var inactiveRevision = supplier.Revision;
        supplier.Deactivate();
        Assert.AreEqual(inactiveRevision, supplier.Revision);
    }
}
