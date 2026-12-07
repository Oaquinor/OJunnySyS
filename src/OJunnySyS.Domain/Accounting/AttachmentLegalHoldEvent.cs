using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

/// <summary>Append-only evidence for a legal-hold decision on a private attachment.</summary>
public sealed class AttachmentLegalHoldEvent : TenantEntity
{
    private AttachmentLegalHoldEvent() { }

    public AttachmentLegalHoldEvent(Guid tenantId, string attachmentKind, Guid attachmentId,
        string parentNumber, string fileName, string sha256, bool holdPlaced, string reason,
        Guid actorUserId, DateTimeOffset occurredAtUtc, long attachmentRevision) : base(tenantId)
    {
        if (attachmentKind is not ("SupplierInvoice" or "ExpenseApproval") || attachmentId == Guid.Empty)
            throw new DomainException("El adjunto relacionado con el bloqueo no es válido.");
        if (actorUserId == Guid.Empty || attachmentRevision < 2)
            throw new DomainException("El usuario o la revisión del bloqueo no son válidos.");
        if (string.IsNullOrWhiteSpace(parentNumber) || parentNumber.Length > 100 ||
            string.IsNullOrWhiteSpace(fileName) || fileName.Length > 180 ||
            string.IsNullOrWhiteSpace(sha256) || sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
            throw new DomainException("La referencia de auditoría del adjunto no es válida.");
        var normalizedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedReason) || normalizedReason.Length is < 3 or > 500)
            throw new DomainException("El motivo debe tener entre 3 y 500 caracteres.");
        if (occurredAtUtc == default) throw new DomainException("La fecha del evento es obligatoria.");

        AttachmentKind = attachmentKind;
        AttachmentId = attachmentId;
        ParentNumber = parentNumber;
        FileName = fileName;
        Sha256 = sha256;
        HoldPlaced = holdPlaced;
        Reason = normalizedReason;
        ActorUserId = actorUserId;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
        AttachmentRevision = attachmentRevision;
    }

    public string AttachmentKind { get; private set; } = string.Empty;
    public Guid AttachmentId { get; private set; }
    public string ParentNumber { get; private set; } = string.Empty;
    public string FileName { get; private set; } = string.Empty;
    public string Sha256 { get; private set; } = string.Empty;
    public bool HoldPlaced { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public Guid ActorUserId { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public long AttachmentRevision { get; private set; }
}
