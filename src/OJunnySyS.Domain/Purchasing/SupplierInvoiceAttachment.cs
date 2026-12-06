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
    public bool IsUnderLegalHold { get; private set; }
    public string? LegalHoldReason { get; private set; }
    public Guid? LegalHoldPlacedByUserId { get; private set; }
    public DateTimeOffset? LegalHoldPlacedAtUtc { get; private set; }
    public string? LegalHoldReleaseReason { get; private set; }
    public Guid? LegalHoldReleasedByUserId { get; private set; }
    public DateTimeOffset? LegalHoldReleasedAtUtc { get; private set; }
    public long Revision { get; private set; } = 1;

    public void PlaceLegalHold(Guid actorId, string reason, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsureLegalHoldRevision(expectedRevision);
        if (IsUnderLegalHold) throw new DomainException("El adjunto ya tiene un bloqueo legal activo.");
        LegalHoldReason = ValidateLegalHoldReason(reason);
        LegalHoldPlacedByUserId = RequireActor(actorId);
        LegalHoldPlacedAtUtc = RequireInstant(nowUtc);
        LegalHoldReleaseReason = null; LegalHoldReleasedByUserId = null; LegalHoldReleasedAtUtc = null;
        IsUnderLegalHold = true; AdvanceLegalHoldRevision();
    }

    public void ReleaseLegalHold(Guid actorId, string reason, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsureLegalHoldRevision(expectedRevision);
        if (!IsUnderLegalHold) throw new DomainException("El adjunto no tiene un bloqueo legal activo.");
        LegalHoldReleaseReason = ValidateLegalHoldReason(reason);
        LegalHoldReleasedByUserId = RequireActor(actorId);
        LegalHoldReleasedAtUtc = RequireInstant(nowUtc);
        IsUnderLegalHold = false; AdvanceLegalHoldRevision();
    }

    private void EnsureLegalHoldRevision(long expectedRevision)
    {
        if (expectedRevision != Revision) throw new ConcurrencyConflictException("El estado de conservación cambió en otra sesión. Recarga antes de continuar.");
    }

    private void AdvanceLegalHoldRevision() { Revision = checked(Revision + 1); MarkUpdated(); }
    private static Guid RequireActor(Guid actorId) => actorId == Guid.Empty ? throw new DomainException("El usuario responsable es obligatorio.") : actorId;
    private static DateTimeOffset RequireInstant(DateTimeOffset value) => value == default ? throw new DomainException("La fecha de la operación es obligatoria.") : value.ToUniversalTime();
    private static string ValidateLegalHoldReason(string value)
    {
        var reason = value?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length is < 3 or > 500)
            throw new DomainException("El motivo debe tener entre 3 y 500 caracteres.");
        return reason;
    }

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
