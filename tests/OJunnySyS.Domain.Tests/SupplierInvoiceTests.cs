using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class SupplierInvoiceTests
{
    [TestMethod]
    public void Invoice_totals_are_derived_from_received_line_snapshots()
    {
        var tenantId = Guid.NewGuid();
        var invoice = new SupplierInvoice(tenantId, Guid.NewGuid(), "C-20261128-0001", Guid.NewGuid(), "Proveedor",
            "FAC-102", new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 28), Guid.NewGuid(), null,
            [new SupplierInvoiceLine(tenantId, Guid.NewGuid(), Guid.NewGuid(), "SKU-A", "Producto A", 2, 50m, .18m),
             new SupplierInvoiceLine(tenantId, Guid.NewGuid(), Guid.NewGuid(), "SKU-B", "Producto B", 1, 20m, 0m)]);

        Assert.AreEqual(120m, invoice.Subtotal);
        Assert.AreEqual(18m, invoice.TaxAmount);
        Assert.AreEqual(138m, invoice.Total);
        Assert.AreEqual(2, invoice.Lines.Count);
    }

    [TestMethod]
    public void Invoice_rejects_invalid_due_dates_and_lines_from_another_tenant()
    {
        var tenantId = Guid.NewGuid();
        var line = new SupplierInvoiceLine(tenantId, Guid.NewGuid(), Guid.NewGuid(), "SKU-A", "Producto A", 1, 50m, 0m);
        var issuedOn = new DateOnly(2026, 11, 28);
        Assert.Throws<DomainException>(() => new SupplierInvoice(tenantId, Guid.NewGuid(), "C-1", Guid.NewGuid(), "Proveedor",
            "FAC-103", issuedOn, issuedOn.AddDays(-1), Guid.NewGuid(), null, [line]));
        Assert.Throws<DomainException>(() => new SupplierInvoice(tenantId, Guid.NewGuid(), "C-1", Guid.NewGuid(), "Proveedor",
            "FAC-104", issuedOn, null, Guid.NewGuid(), null,
            [new SupplierInvoiceLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "SKU-X", "Otro", 1, 20m, 0m)]));
    }
}
