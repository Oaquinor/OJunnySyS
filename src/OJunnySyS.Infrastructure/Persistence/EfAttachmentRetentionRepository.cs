using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfAttachmentRetentionRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IAttachmentRetentionRepository
{
    public async Task<AttachmentRetentionPageDto> GetPageAsync(int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;

        var supplierAttachments =
            from attachment in db.SupplierInvoiceAttachments.AsNoTracking()
            join invoice in db.SupplierInvoices.AsNoTracking()
                on new { attachment.TenantId, InvoiceId = attachment.SupplierInvoiceId }
                equals new { invoice.TenantId, InvoiceId = invoice.Id }
            select new RetentionRow(attachment.Id, RetentionAttachmentKind.SupplierInvoice, invoice.InvoiceNumber,
                attachment.FileName, attachment.SizeBytes, attachment.Sha256, invoice.IssuedOn,
                attachment.CreatedAtUtc, attachment.IsUnderLegalHold, attachment.LegalHoldReason,
                attachment.LegalHoldPlacedByUserId, attachment.LegalHoldPlacedAtUtc,
                attachment.LegalHoldReleaseReason, attachment.LegalHoldReleasedByUserId,
                attachment.LegalHoldReleasedAtUtc, attachment.Revision);

        var expenseAttachments =
            from attachment in db.ExpenseApprovalAttachments.AsNoTracking()
            join request in db.ExpenseApprovalRequests.AsNoTracking()
                on new { attachment.TenantId, RequestId = attachment.ExpenseApprovalRequestId }
                equals new { request.TenantId, RequestId = request.Id }
            select new RetentionRow(attachment.Id, RetentionAttachmentKind.ExpenseApproval, request.Number,
                attachment.FileName, attachment.SizeBytes, attachment.Sha256, request.IssuedOn,
                attachment.CreatedAtUtc, attachment.IsUnderLegalHold, attachment.LegalHoldReason,
                attachment.LegalHoldPlacedByUserId, attachment.LegalHoldPlacedAtUtc,
                attachment.LegalHoldReleaseReason, attachment.LegalHoldReleasedByUserId,
                attachment.LegalHoldReleasedAtUtc, attachment.Revision);

        var combined = supplierAttachments.Concat(expenseAttachments);
        var total = await combined.CountAsync(cancellationToken);
        var rows = await combined.OrderByDescending(x => x.UploadedAtUtc).ThenBy(x => x.Id)
            .Skip((int)Math.Min(int.MaxValue, (long)(page - 1) * pageSize)).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new(rows.Select(row => new AttachmentRetentionItemDto(row.Id, row.Kind, row.ParentNumber,
            row.FileName, row.SizeBytes, row.Sha256, row.DocumentDate,
            row.UploadedAtUtc, row.IsUnderLegalHold, row.LegalHoldReason, row.LegalHoldPlacedByUserId,
            row.LegalHoldPlacedAtUtc, row.LegalHoldReleaseReason, row.LegalHoldReleasedByUserId,
            row.LegalHoldReleasedAtUtc, row.Revision)).ToArray(), page, pageSize, total);
    }

    public async Task SetLegalHoldAsync(SetAttachmentLegalHoldRequest request,
        CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var actorId = tenantContext.CurrentUserId ?? throw new DomainException("No se identificó el usuario responsable.");
        await tenantAccess.EnsureCanOperateAsync(tenantId, actorId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = actorId;
        var now = DateTimeOffset.UtcNow;

        try
        {
            switch (request.Kind)
            {
                case RetentionAttachmentKind.SupplierInvoice:
                {
                    var attachment = await db.SupplierInvoiceAttachments.SingleOrDefaultAsync(
                        x => x.Id == request.AttachmentId, cancellationToken)
                        ?? throw new DomainException("No se encontró el comprobante dentro de la empresa activa.");
                    if (request.PlaceHold) attachment.PlaceLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    else attachment.ReleaseLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    break;
                }
                case RetentionAttachmentKind.ExpenseApproval:
                {
                    var attachment = await db.ExpenseApprovalAttachments.SingleOrDefaultAsync(
                        x => x.Id == request.AttachmentId, cancellationToken)
                        ?? throw new DomainException("No se encontró el comprobante dentro de la empresa activa.");
                    if (request.PlaceHold) attachment.PlaceLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    else attachment.ReleaseLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    break;
                }
                default:
                    throw new DomainException("El tipo de comprobante no es válido.");
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("Otro usuario cambió el bloqueo legal. Recarga antes de continuar.");
        }
    }

    private sealed record RetentionRow(Guid Id, RetentionAttachmentKind Kind, string ParentNumber,
        string FileName, int SizeBytes, string Sha256, DateOnly DocumentDate, DateTimeOffset UploadedAtUtc,
        bool IsUnderLegalHold, string? LegalHoldReason, Guid? LegalHoldPlacedByUserId,
        DateTimeOffset? LegalHoldPlacedAtUtc, string? LegalHoldReleaseReason,
        Guid? LegalHoldReleasedByUserId, DateTimeOffset? LegalHoldReleasedAtUtc, long Revision);
}
