using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IAttachmentRetentionRepository
{
    Task<AttachmentRetentionPageDto> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttachmentLegalHoldEventDto>> GetLegalHoldHistoryAsync(RetentionAttachmentKind kind,
        Guid attachmentId, CancellationToken cancellationToken = default);
    Task<AttachmentRetentionArchiveSource> GetArchiveSourceAsync(RetentionAttachmentKind kind, Guid attachmentId,
        CancellationToken cancellationToken = default);
    Task SetLegalHoldAsync(SetAttachmentLegalHoldRequest request, CancellationToken cancellationToken = default);
}
