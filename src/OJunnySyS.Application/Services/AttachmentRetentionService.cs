using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class AttachmentRetentionService(IAttachmentRetentionRepository repository)
{
    public Task<AttachmentRetentionPageDto> GetPageAsync(int page = 1, int pageSize = 25,
        CancellationToken cancellationToken = default) =>
        repository.GetPageAsync(Math.Max(1, page), Math.Clamp(pageSize, 10, 50), cancellationToken);

    public Task<IReadOnlyList<AttachmentLegalHoldEventDto>> GetLegalHoldHistoryAsync(RetentionAttachmentKind kind,
        Guid attachmentId, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(kind) || attachmentId == Guid.Empty)
            throw new DomainException("El adjunto seleccionado no es válido.");
        return repository.GetLegalHoldHistoryAsync(kind, attachmentId, cancellationToken);
    }

    public Task SetLegalHoldAsync(SetAttachmentLegalHoldRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(request.Kind) || request.AttachmentId == Guid.Empty || request.ExpectedRevision < 1)
            throw new DomainException("El archivo o la revisión de conservación no es válido.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 3 or > 500)
            throw new DomainException("El motivo debe tener entre 3 y 500 caracteres.");
        return repository.SetLegalHoldAsync(request with { Reason = request.Reason.Trim() }, cancellationToken);
    }
}
