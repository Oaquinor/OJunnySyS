using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

/// <summary>Private evidence attached to an expense approval request.</summary>
public sealed class ExpenseApprovalAttachment : TenantEntity
{
    public const int MaxFileBytes = PrivateAttachmentFile.MaxFileBytes;
    private ExpenseApprovalAttachment() { }

    public ExpenseApprovalAttachment(Guid tenantId, Guid requestId, Guid uploadedByUserId,
        string fileName, string contentType, byte[] content) : base(tenantId)
    {
        if (requestId == Guid.Empty || uploadedByUserId == Guid.Empty)
            throw new DomainException("La solicitud y el usuario responsable del adjunto son obligatorios.");
        var file = PrivateAttachmentFile.Validate(fileName, contentType, content);
        ExpenseApprovalRequestId = requestId; UploadedByUserId = uploadedByUserId;
        FileName = file.FileName; ContentType = file.ContentType; SizeBytes = file.SizeBytes; Sha256 = file.Sha256;
    }

    public Guid ExpenseApprovalRequestId { get; private set; }
    public Guid UploadedByUserId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public int SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;
}

/// <summary>Kept apart from metadata so approval list queries do not materialize file payloads.</summary>
public sealed class ExpenseApprovalAttachmentContent : TenantEntity
{
    private ExpenseApprovalAttachmentContent() { }
    public ExpenseApprovalAttachmentContent(Guid tenantId, Guid attachmentId, byte[] content) : base(tenantId)
    {
        if (attachmentId == Guid.Empty || content is not { Length: > 0 and <= ExpenseApprovalAttachment.MaxFileBytes })
            throw new DomainException("El contenido del comprobante no es válido.");
        AttachmentId = attachmentId; Content = content.ToArray();
    }
    public Guid AttachmentId { get; private set; }
    public byte[] Content { get; private set; } = [];
    public byte[] CopyContent() => Content.ToArray();
}
