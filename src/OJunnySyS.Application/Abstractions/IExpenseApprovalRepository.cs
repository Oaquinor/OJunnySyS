using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Abstractions;

public interface IExpenseApprovalRepository
{
    Task<IReadOnlyList<ExpenseApprovalRequest>> GetRecentAsync(int take, CancellationToken cancellationToken = default);
    Task<ExpenseApprovalRequest> CreateAsync(CreateExpenseApprovalRequest request, Guid actorId, CancellationToken cancellationToken = default);
    Task<ExpenseApprovalRequest> ApproveAsync(Guid id, Guid actorId, DecideExpenseApprovalRequest request, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<ExpenseApprovalRequest> RejectAsync(Guid id, Guid actorId, DecideExpenseApprovalRequest request, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<ExpenseApprovalRequest> CancelAsync(Guid id, Guid actorId, long expectedRevision, CancellationToken cancellationToken = default);
    Task<ExpenseApprovalAttachment> AddAttachmentAsync(Guid requestId, CreateExpenseApprovalAttachmentRequest request, Guid actorId, CancellationToken cancellationToken = default);
    Task<ExpenseApprovalAttachmentFileDto> GetAttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken cancellationToken = default);
}
