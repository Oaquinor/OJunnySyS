using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Contracts;

public sealed record CreateExpenseApprovalRequest(DateOnly IssuedOn, string Description, Guid? SupplierId,
    string? SupplierDocumentNumber, Guid? TaxProfileId, decimal Subtotal, Guid ExpenseAccountId,
    Guid? CostCenterId, string? Justification, CreateExpenseApprovalAttachmentRequest? Attachment = null);
public sealed record CreateExpenseApprovalAttachmentRequest(string FileName, string ContentType, byte[] Content);
public sealed record ExpenseApprovalAttachmentDto(Guid Id, string FileName, string ContentType, int SizeBytes,
    string Sha256, Guid UploadedByUserId, DateTimeOffset UploadedAtUtc);
public sealed record ExpenseApprovalAttachmentFileDto(string FileName, string ContentType, byte[] Content);
public sealed record DecideExpenseApprovalRequest(string? Note, long ExpectedRevision);
public sealed record ExpenseApprovalDto(Guid Id, string Number, Guid RequestedByUserId, DateOnly IssuedOn,
    string Description, Guid? SupplierId, string? SupplierName, string? SupplierDocumentNumber,
    Guid? TaxProfileId, decimal TaxRate, decimal Subtotal, decimal TaxAmount, decimal Total,
    Guid ExpenseAccountId, string ExpenseAccountCode, string ExpenseAccountName,
    Guid? CostCenterId, string? CostCenterName, string? Justification, ExpenseApprovalStatus Status,
    Guid? DecidedByUserId, DateTimeOffset? DecidedAtUtc, string? DecisionNote, Guid? ExpenseId,
    long Revision, DateTimeOffset CreatedAtUtc, IReadOnlyList<ExpenseApprovalAttachmentDto>? Attachments = null);

public static class ExpenseApprovalMappings
{
    public static ExpenseApprovalDto ToDto(this ExpenseApprovalRequest x) => new(x.Id, x.Number,
        x.RequestedByUserId, x.IssuedOn, x.Description, x.SupplierId, x.SupplierName,
        x.SupplierDocumentNumber, x.TaxProfileId, x.TaxRate, x.Subtotal, x.TaxAmount, x.Total,
        x.ExpenseAccountId, x.ExpenseAccountCode, x.ExpenseAccountName, x.CostCenterId,
        x.CostCenterName, x.Justification, x.Status, x.DecidedByUserId, x.DecidedAtUtc,
        x.DecisionNote, x.ExpenseId, x.Revision, x.CreatedAtUtc,
        x.Attachments.OrderBy(a => a.CreatedAtUtc).Select(a => new ExpenseApprovalAttachmentDto(a.Id,
            a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.UploadedByUserId, a.CreatedAtUtc)).ToArray());
}
