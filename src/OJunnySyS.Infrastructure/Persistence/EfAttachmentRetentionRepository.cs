using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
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

    public async Task<IReadOnlyList<AttachmentLegalHoldEventDto>> GetLegalHoldHistoryAsync(
        RetentionAttachmentKind kind, Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var actorId = tenantContext.CurrentUserId;
        await tenantAccess.EnsureCanOperateAsync(tenantId, actorId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = actorId;

        var attachmentKind = kind.ToString();
        var events = await db.AttachmentLegalHoldEvents.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.AttachmentKind == attachmentKind && x.AttachmentId == attachmentId)
            .OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id).Take(100)
            .Select(x => new { x.Id, x.HoldPlaced, x.Reason, x.FileName, x.ParentNumber, x.Sha256,
                x.ActorUserId, x.OccurredAtUtc, x.AttachmentRevision })
            .ToListAsync(cancellationToken);
        var actorIds = events.Select(x => x.ActorUserId).Distinct().ToArray();
        var actorNames = actorIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Users.AsNoTracking().Where(x => x.TenantId == tenantId && actorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
        return events.Select(x => new AttachmentLegalHoldEventDto(x.Id, x.HoldPlaced, x.Reason,
            x.FileName, x.ParentNumber, x.Sha256, x.ActorUserId,
            actorNames.GetValueOrDefault(x.ActorUserId, "Usuario no disponible"), x.OccurredAtUtc,
            x.AttachmentRevision)).ToArray();
    }

    public async Task<AttachmentRetentionArchiveSource> GetArchiveSourceAsync(RetentionAttachmentKind kind,
        Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var actorId = tenantContext.CurrentUserId;
        await tenantAccess.EnsureCanOperateAsync(tenantId, actorId, cancellationToken);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = actorId;

        return kind switch
        {
            RetentionAttachmentKind.SupplierInvoice => await (
                from attachment in db.SupplierInvoiceAttachments.AsNoTracking()
                join invoice in db.SupplierInvoices.AsNoTracking()
                    on new { attachment.TenantId, InvoiceId = attachment.SupplierInvoiceId }
                    equals new { invoice.TenantId, InvoiceId = invoice.Id }
                join content in db.SupplierInvoiceAttachmentContents.AsNoTracking()
                    on new { attachment.TenantId, AttachmentId = attachment.Id }
                    equals new { content.TenantId, content.AttachmentId }
                where attachment.Id == attachmentId
                select new AttachmentRetentionArchiveSource(kind, invoice.InvoiceNumber, invoice.IssuedOn,
                    attachment.FileName, attachment.ContentType, attachment.SizeBytes, attachment.Sha256,
                    attachment.CreatedAtUtc, content.Content))
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("No se encontró el comprobante dentro de la empresa activa."),
            RetentionAttachmentKind.ExpenseApproval => await (
                from attachment in db.ExpenseApprovalAttachments.AsNoTracking()
                join request in db.ExpenseApprovalRequests.AsNoTracking()
                    on new { attachment.TenantId, RequestId = attachment.ExpenseApprovalRequestId }
                    equals new { request.TenantId, RequestId = request.Id }
                join content in db.ExpenseApprovalAttachmentContents.AsNoTracking()
                    on new { attachment.TenantId, AttachmentId = attachment.Id }
                    equals new { content.TenantId, content.AttachmentId }
                where attachment.Id == attachmentId
                select new AttachmentRetentionArchiveSource(kind, request.Number, request.IssuedOn,
                    attachment.FileName, attachment.ContentType, attachment.SizeBytes, attachment.Sha256,
                    attachment.CreatedAtUtc, content.Content))
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("No se encontró el comprobante dentro de la empresa activa."),
            _ => throw new DomainException("El tipo de comprobante no es válido.")
        };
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
        string parentNumber = string.Empty;
        string fileName = string.Empty;
        string sha256 = string.Empty;
        long revision = 0;

        try
        {
            switch (request.Kind)
            {
                case RetentionAttachmentKind.SupplierInvoice:
                {
                    var attachment = await db.SupplierInvoiceAttachments.SingleOrDefaultAsync(
                        x => x.Id == request.AttachmentId, cancellationToken)
                        ?? throw new DomainException("No se encontró el comprobante dentro de la empresa activa.");
                    var invoice = await db.SupplierInvoices.AsNoTracking()
                        .SingleOrDefaultAsync(x => x.Id == attachment.SupplierInvoiceId, cancellationToken)
                        ?? throw new DomainException("No se encontró la factura de proveedor del comprobante.");
                    if (request.PlaceHold) attachment.PlaceLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    else attachment.ReleaseLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    parentNumber = invoice.InvoiceNumber; fileName = attachment.FileName; sha256 = attachment.Sha256; revision = attachment.Revision;
                    break;
                }
                case RetentionAttachmentKind.ExpenseApproval:
                {
                    var attachment = await db.ExpenseApprovalAttachments.SingleOrDefaultAsync(
                        x => x.Id == request.AttachmentId, cancellationToken)
                        ?? throw new DomainException("No se encontró el comprobante dentro de la empresa activa.");
                    var approval = await db.ExpenseApprovalRequests.AsNoTracking()
                        .SingleOrDefaultAsync(x => x.Id == attachment.ExpenseApprovalRequestId, cancellationToken)
                        ?? throw new DomainException("No se encontró la solicitud de gasto del comprobante.");
                    if (request.PlaceHold) attachment.PlaceLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    else attachment.ReleaseLegalHold(actorId, request.Reason, request.ExpectedRevision, now);
                    parentNumber = approval.Number; fileName = attachment.FileName; sha256 = attachment.Sha256; revision = attachment.Revision;
                    break;
                }
                default:
                    throw new DomainException("El tipo de comprobante no es válido.");
            }

            db.AttachmentLegalHoldEvents.Add(new AttachmentLegalHoldEvent(tenantId, request.Kind.ToString(),
                request.AttachmentId, parentNumber, fileName, sha256, request.PlaceHold,
                request.Reason, actorId, now, revision));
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
