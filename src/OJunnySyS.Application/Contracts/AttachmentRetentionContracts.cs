namespace OJunnySyS.Application.Contracts;

public enum RetentionAttachmentKind { SupplierInvoice, ExpenseApproval }

public sealed record AttachmentRetentionItemDto(Guid Id, RetentionAttachmentKind Kind, string ParentNumber,
    string FileName, int SizeBytes, string Sha256, DateOnly DocumentDate,
    DateTimeOffset UploadedAtUtc, bool IsUnderLegalHold, string? LegalHoldReason,
    Guid? LegalHoldPlacedByUserId, DateTimeOffset? LegalHoldPlacedAtUtc, string? LegalHoldReleaseReason,
    Guid? LegalHoldReleasedByUserId, DateTimeOffset? LegalHoldReleasedAtUtc, long Revision);

public sealed record AttachmentRetentionPageDto(IReadOnlyList<AttachmentRetentionItemDto> Items,
    int Page, int PageSize, int TotalCount);

public sealed record AttachmentRetentionArchiveSource(RetentionAttachmentKind Kind, string ParentNumber,
    DateOnly DocumentDate, string FileName, string ContentType, int SizeBytes, string Sha256,
    DateTimeOffset UploadedAtUtc, byte[] Content);

public sealed record AttachmentRetentionArchiveFile(string FileName, byte[] Content);

public sealed record AttachmentLegalHoldEventDto(Guid Id, bool HoldPlaced, string Reason, string FileName,
    string ParentNumber, string Sha256, Guid ActorUserId, string ActorName, DateTimeOffset OccurredAtUtc,
    long AttachmentRevision);

public sealed record SetAttachmentLegalHoldRequest(RetentionAttachmentKind Kind, Guid AttachmentId,
    bool PlaceHold, string Reason, long ExpectedRevision);
