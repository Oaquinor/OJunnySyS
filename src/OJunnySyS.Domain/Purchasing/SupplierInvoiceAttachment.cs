using System.Security.Cryptography;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Purchasing;

/// <summary>Private, tenant-owned evidence attached to a supplier invoice.</summary>
public sealed class SupplierInvoiceAttachment : TenantEntity
{
    public const int MaxFileBytes = 8 * 1024 * 1024;
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    { "application/pdf", "image/jpeg", "image/png" };

    private SupplierInvoiceAttachment() { }

    public SupplierInvoiceAttachment(Guid tenantId, Guid supplierInvoiceId, Guid uploadedByUserId,
        string fileName, string contentType, byte[] content) : base(tenantId)
    {
        if (supplierInvoiceId == Guid.Empty || uploadedByUserId == Guid.Empty)
            throw new DomainException("La factura y el usuario responsable del adjunto son obligatorios.");
        if (content is not { Length: > 0 and <= MaxFileBytes })
            throw new DomainException("El comprobante debe tener un tamaño máximo de 8 MB.");
        var safeName = Path.GetFileName(fileName?.Trim().Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(safeName) || safeName.Length > 180 || safeName.Any(char.IsControl))
            throw new DomainException("El nombre del comprobante no es válido.");
        if (!AllowedTypes.Contains(contentType))
            throw new DomainException("Adjunta un comprobante PDF, JPEG o PNG.");
        var extension = Path.GetExtension(safeName);
        var extensionMatches = contentType.ToLowerInvariant() switch
        {
            "application/pdf" => extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase),
            "image/jpeg" => extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase),
            "image/png" => extension.Equals(".png", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
        if (!extensionMatches) throw new DomainException("La extensión del archivo no coincide con su tipo.");
        if (!MatchesSignature(content, contentType))
            throw new DomainException("El contenido del archivo no coincide con el tipo de comprobante seleccionado.");

        SupplierInvoiceId = supplierInvoiceId;
        UploadedByUserId = uploadedByUserId;
        FileName = safeName;
        ContentType = contentType.ToLowerInvariant();
        SizeBytes = content.Length;
        Sha256 = Convert.ToHexString(SHA256.HashData(content));
    }

    public Guid SupplierInvoiceId { get; private set; }
    public Guid UploadedByUserId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public int SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;

    public static string ComputeSha256(byte[] content)
    {
        if (content is not { Length: > 0 and <= MaxFileBytes })
            throw new DomainException("El comprobante debe tener un tamaño máximo de 8 MB.");
        return Convert.ToHexString(SHA256.HashData(content));
    }

    private static bool MatchesSignature(ReadOnlySpan<byte> content, string contentType)
    {
        if (contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
            return content.Length >= 5 && content[..5].SequenceEqual("%PDF-"u8);
        ReadOnlySpan<byte> png = [137, 80, 78, 71, 13, 10, 26, 10];
        if (contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
            return content.Length >= png.Length && content[..png.Length].SequenceEqual(png);
        return contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
            && content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF;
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
