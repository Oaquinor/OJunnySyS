using System.Text;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class SupplierInvoiceAttachmentTests
{
    [TestMethod]
    public void Keeps_private_invoice_file_with_verified_mime_and_hash()
    {
        var tenantId = Guid.NewGuid();
        var bytes = "%PDF-1.7\ncomprobante"u8.ToArray();
        var attachment = new SupplierInvoiceAttachment(tenantId, Guid.NewGuid(), Guid.NewGuid(),
            "../Factura-001.pdf", "application/pdf", bytes);

        Assert.AreEqual("Factura-001.pdf", attachment.FileName);
        Assert.AreEqual(bytes.Length, attachment.SizeBytes);
        Assert.AreEqual(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)), attachment.Sha256);
        var content = new SupplierInvoiceAttachmentContent(tenantId, attachment.Id, bytes);
        CollectionAssert.AreEqual(bytes, content.CopyContent());
    }

    [TestMethod]
    public void Rejects_mime_spoofed_and_oversized_supplier_invoice_files()
    {
        Assert.Throws<DomainException>(() => new SupplierInvoiceAttachment(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "factura.pdf", "application/pdf", [0x89, 0x50, 0x4E, 0x47]));
        Assert.Throws<DomainException>(() => new SupplierInvoiceAttachment(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "factura.jpg", "application/pdf", "%PDF-1.7"u8.ToArray()));
        Assert.Throws<DomainException>(() => new SupplierInvoiceAttachment(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "factura.pdf", "application/pdf", new byte[SupplierInvoiceAttachment.MaxFileBytes + 1]));
    }

    [TestMethod]
    public void Legal_hold_requires_reason_revision_and_active_state()
    {
        var attachment = new SupplierInvoiceAttachment(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "factura.pdf", "application/pdf", "%PDF-1.7"u8.ToArray());
        var actorId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        Assert.Throws<DomainException>(() => attachment.PlaceLegalHold(actorId, "  ", 1, now));
        Assert.Throws<ConcurrencyConflictException>(() => attachment.PlaceLegalHold(actorId, "Auditoría fiscal", 2, now));

        attachment.PlaceLegalHold(actorId, "Auditoría fiscal", 1, now);

        Assert.IsTrue(attachment.IsUnderLegalHold);
        Assert.AreEqual(2L, attachment.Revision);
        Assert.AreEqual(actorId, attachment.LegalHoldPlacedByUserId);
        Assert.AreEqual("Auditoría fiscal", attachment.LegalHoldReason);
        Assert.Throws<DomainException>(() => attachment.PlaceLegalHold(actorId, "Duplicado", 2, now));

        attachment.ReleaseLegalHold(actorId, "Proceso concluido", 2, now.AddMinutes(1));

        Assert.IsFalse(attachment.IsUnderLegalHold);
        Assert.AreEqual(3L, attachment.Revision);
        Assert.AreEqual("Proceso concluido", attachment.LegalHoldReleaseReason);
        Assert.Throws<DomainException>(() => attachment.ReleaseLegalHold(actorId, "De nuevo", 3, now));
    }

    [TestMethod]
    public void Limits_invoice_to_five_unique_attachments_and_deduplicates_the_same_content()
    {
        var tenantId = Guid.NewGuid();
        var invoice = new SupplierInvoice(tenantId, Guid.NewGuid(), "OC-1", Guid.NewGuid(), "Proveedor Demo",
            "B0100000001", new DateOnly(2026, 12, 1), null, Guid.NewGuid(), null,
            [new SupplierInvoiceLine(tenantId, Guid.NewGuid(), Guid.NewGuid(), "SKU-1", "Producto", 1, 100m, 0m)]);
        var uploader = Guid.NewGuid();
        var pdf = "%PDF-1.7"u8.ToArray();
        var first = invoice.AddAttachment(uploader, "factura.pdf", "application/pdf", pdf);
        Assert.AreSame(first, invoice.AddAttachment(uploader, "copia.pdf", "application/pdf", pdf));
        Assert.Throws<DomainException>(() => invoice.AddAttachment(uploader, "spoof.png", "image/png", pdf));

        for (var index = 1; index < 5; index++)
            invoice.AddAttachment(uploader, $"factura-{index}.pdf", "application/pdf", Encoding.UTF8.GetBytes($"%PDF-1.{index}"));

        Assert.Throws<DomainException>(() => invoice.AddAttachment(uploader, "sexta.pdf", "application/pdf", "%PDF-2.0"u8.ToArray()));
    }
}
