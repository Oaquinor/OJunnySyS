using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Purchasing;

/// <summary>Private, tenant-owned evidence attached to a supplier invoice.</summary>
public sealed class SupplierInvoiceAttachment : TenantEntity
{
    public const int MaxFileBytes = PrivateAttachmentFile.MaxFileBytes;

    private SupplierInvoiceAttachment() { }

    public SupplierInvoiceAttachment(Guid tenantId, Guid supplierInvoiceId, Guid uploadedByUserId,
        string fileName, string contentType, byte[] content) : base(tenantId)
    {
        if (supplierInvoiceId == Guid.Empty || uploadedByUserId == Guid.Empty)
            throw new DomainException("La factura y el usuario responsable del adjunto son obligatorios.");
        var file = PrivateAttachmentFile.Validate(fileName, contentType, content);

        SupplierInvoiceId = supplierInvoiceId;
        UploadedByUserId = uploadedByUserId;
        FileName = file.FileName;
        ContentType = file.ContentType;
        SizeBytes = file.SizeBytes;
        Sha256 = file.Sha256;
    }

    public Guid SupplierInvoiceId { get; private set; }
    public Guid UploadedByUserId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public int SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;

    public static string ComputeSha256(byte[] content)
    {
        return PrivateAttachmentFile.ComputeSha256(content);
    }
}

/// <summary>Separately stored payload so invoice lists only load attachment metadata.</summary>
public sealed class SupplierInvoiceAttachmentContent : TenantEntity
{
    private SupplierInvoiceAttachmentContent() { }

    public SupplierInvoiceAttachmentContent(Guid tenantId, Guid attachmentId, byte[] content) : base(tenantId)
    {
        if (attachmentId == Guid.Empty || content is not { Length: > 0 and <= SupplierInvoiceAttachment.MaxFileBytes })
            throw new DomainException("El contenido del comprobante no es válido.");
        AttachmentId = attachmentId;
        Content = content.ToArray();
    }

    public Guid AttachmentId { get; private set; }
    public byte[] Content { get; private set; } = [];

    public byte[] CopyContent() => Content.ToArray();
}
