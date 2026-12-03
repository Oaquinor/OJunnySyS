using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class ExpenseApprovalService(IExpenseApprovalRepository repository, IBusinessClock clock)
{
    public async Task<IReadOnlyList<ExpenseApprovalDto>> GetRecentAsync(int take = 100, CancellationToken ct = default) =>
        (await repository.GetRecentAsync(Math.Clamp(take, 1, 250), ct)).Select(x => x.ToDto()).ToArray();

    public async Task<ExpenseApprovalDto> CreateAsync(CreateExpenseApprovalRequest request, Guid actorId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var today = DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime);
        if (request.IssuedOn > today) throw new DomainException("La fecha del gasto no puede estar en el futuro.");
        return (await repository.CreateAsync(request with
        {
            Description = request.Description?.Trim() ?? string.Empty,
            SupplierDocumentNumber = string.IsNullOrWhiteSpace(request.SupplierDocumentNumber) ? null : request.SupplierDocumentNumber.Trim(),
            Justification = string.IsNullOrWhiteSpace(request.Justification) ? null : request.Justification.Trim()
        }, actorId, ct)).ToDto();
    }

    public async Task<ExpenseApprovalAttachmentDto> AddAttachmentAsync(Guid requestId,
        CreateExpenseApprovalAttachmentRequest request, Guid actorId, CancellationToken ct = default)
    {
        var attachment = await repository.AddAttachmentAsync(requestId, request, actorId, ct);
        return new ExpenseApprovalAttachmentDto(attachment.Id, attachment.FileName, attachment.ContentType,
            attachment.SizeBytes, attachment.Sha256, attachment.UploadedByUserId, attachment.CreatedAtUtc);
    }

    public Task<ExpenseApprovalAttachmentFileDto> GetAttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct = default) =>
        repository.GetAttachmentAsync(requestId, attachmentId, ct);

    public async Task<ExpenseApprovalDto> ApproveAsync(Guid id, Guid actorId, DecideExpenseApprovalRequest request, CancellationToken ct = default) =>
        (await repository.ApproveAsync(id, actorId, request, clock.UtcNow, ct)).ToDto();
    public async Task<ExpenseApprovalDto> RejectAsync(Guid id, Guid actorId, DecideExpenseApprovalRequest request, CancellationToken ct = default) =>
        (await repository.RejectAsync(id, actorId, request, clock.UtcNow, ct)).ToDto();
    public async Task<ExpenseApprovalDto> CancelAsync(Guid id, Guid actorId, long expectedRevision, CancellationToken ct = default) =>
        (await repository.CancelAsync(id, actorId, expectedRevision, ct)).ToDto();
}
