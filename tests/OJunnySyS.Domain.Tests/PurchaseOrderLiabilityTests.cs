using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class PurchaseOrderLiabilityTests
{
    [TestMethod]
    public void PayableBalanceStartsAtReceiptAndCumulativeTaxRoundsAcrossPartialDocuments()
    {
        var tenantId = Guid.NewGuid();
        var supplier = new Supplier(tenantId, "Proveedor de prueba", null, "proveedor@example.test", "8095550100");
        var line = new PurchaseOrderLine(Guid.NewGuid(), "ROUND-01", "Artículo redondeado", 3, .10m, .05m);
        var order = new PurchaseOrder(tenantId, "PO-ROUND-01", supplier, [line], warehouseId: Guid.NewGuid());

        Assert.AreEqual(0m, order.BalanceDue, "Crear una orden no reconoce el pasivo antes de recibir bienes.");
        var payment = new SupplierPayment(tenantId, order.Id, Guid.NewGuid(), Guid.NewGuid(), .11m,
            SupplierPaymentMethod.BankTransfer, null, null, Guid.NewGuid());
        Assert.Throws<DomainException>(() => order.RecordPayment(payment));

        order.Receive(line.Id, 1);
        Assert.AreEqual(.11m, order.BalanceDue);
        order.RecordPayment(payment);
        Assert.AreEqual(0m, order.BalanceDue);
        order.Receive(line.Id, 2);
        Assert.AreEqual(.21m, order.BalanceDue, "El nuevo pasivo corresponde a las dos unidades recibidas y su impuesto acumulado.");

        var invoiceOneLine = new SupplierInvoiceLine(tenantId, line.Id, line.ProductId, line.Sku, line.ProductName, 1, .10m, .05m, .01m);
        var invoiceTwoLine = new SupplierInvoiceLine(tenantId, line.Id, line.ProductId, line.Sku, line.ProductName, 2, .10m, .05m, .01m);
        var firstInvoice = new SupplierInvoice(tenantId, order.Id, order.Number, supplier.Id, supplier.Name,
            "INV-ROUND-01", new DateOnly(2026, 11, 28), null, Guid.NewGuid(), null, [invoiceOneLine]);
        var secondInvoice = new SupplierInvoice(tenantId, order.Id, order.Number, supplier.Id, supplier.Name,
            "INV-ROUND-02", new DateOnly(2026, 11, 28), null, Guid.NewGuid(), null, [invoiceTwoLine]);
        Assert.AreEqual(.32m, firstInvoice.Total + secondInvoice.Total);
        Assert.AreEqual(order.ReceivedTotal, firstInvoice.Total + secondInvoice.Total,
            "Los documentos parciales conservan exactamente el pasivo reconocido por las recepciones.");
    }
}
