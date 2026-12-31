using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfExpenseApprovalRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess) : IExpenseApprovalRepository
{
    public async Task<IReadOnlyList<ExpenseApprovalRequest>> GetRecentAsync(int take, CancellationToken ct = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenantId, userId, ct);
        return await db.ExpenseApprovalRequests.AsNoTracking().AsSplitQuery().Include(x => x.Attachments).OrderByDescending(x => x.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 250)).ToListAsync(ct);
    }

    public async Task<ExpenseApprovalRequest> CreateAsync(CreateExpenseApprovalRequest request, Guid actorId, CancellationToken ct = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(ct);
        EnsureActor(actorId, userId);
        await using var db = await CreateDbContextAsync(tenantId, userId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockTenantAsync(db, tenantId, ct);

        var supplier = request.SupplierId is { } supplierId
            ? await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.IsActive, ct) ?? throw new DomainException("El proveedor no existe o está inactivo en esta empresa.")
            : null;
        if (supplier is null && !string.IsNullOrWhiteSpace(request.SupplierDocumentNumber)) throw new DomainException("Asocia el comprobante a un proveedor.");
        var account = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == request.ExpenseAccountId && x.IsActive && x.Type == AccountType.Expense, ct)
            ?? throw new DomainException("Selecciona una cuenta de gasto activa.");
        var taxRate = 0m;
        if (request.TaxProfileId is { } taxId)
            taxRate = (await db.TaxProfiles.SingleOrDefaultAsync(x => x.Id == taxId && x.IsActive, ct)
                ?? throw new DomainException("El perfil de impuesto no existe o está inactivo.")).Rate;
        var center = request.CostCenterId is { } centerId
            ? await db.CostCenters.SingleOrDefaultAsync(x => x.Id == centerId && x.IsActive, ct) ?? throw new DomainException("El centro de costo no existe o está inactivo.")
            : null;
        var day = request.IssuedOn;
        var count = await db.ExpenseApprovalRequests.CountAsync(x => x.IssuedOn == day, ct);
        var number = $"SG-{day:yyyyMMdd}-{count + 1:00000}";
        var entity = new ExpenseApprovalRequest(tenantId, number, actorId, request.IssuedOn,
            request.Description, supplier?.Id, supplier?.Name, request.SupplierDocumentNumber,
            request.TaxProfileId, taxRate, request.Subtotal, account.Id, account.Code, account.Name,
            center?.Id, center?.Code, center?.Name, request.Justification);
        if (request.Attachment is { } file)
        {
            var attachment = entity.AddAttachment(actorId, file.FileName, file.ContentType, file.Content);
            db.ExpenseApprovalAttachmentContents.Add(new ExpenseApprovalAttachmentContent(tenantId, attachment.Id, file.Content));
        }
        db.ExpenseApprovalRequests.Add(entity);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return entity;
    }

    public Task<ExpenseApprovalRequest> ApproveAsync(Guid id, Guid actorId, DecideExpenseApprovalRequest request, DateTimeOffset nowUtc, CancellationToken ct = default) =>
        DecideAsync(id, actorId, request, nowUtc, approve: true, ct);
    public Task<ExpenseApprovalRequest> RejectAsync(Guid id, Guid actorId, DecideExpenseApprovalRequest request, DateTimeOffset nowUtc, CancellationToken ct = default) =>
        DecideAsync(id, actorId, request, nowUtc, approve: false, ct);

    public async Task<ExpenseApprovalRequest> CancelAsync(Guid id, Guid actorId, long expectedRevision, CancellationToken ct = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(ct);
        EnsureActor(actorId, userId);
        await using var db = await CreateDbContextAsync(tenantId, userId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entity = await LockRequestAsync(db, tenantId, id, ct);
        entity.Cancel(actorId, expectedRevision);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return entity;
    }

    public async Task<ExpenseApprovalAttachment> AddAttachmentAsync(Guid requestId,
        CreateExpenseApprovalAttachmentRequest request, Guid actorId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (tenantId, userId) = await EnsureAccessAsync(ct); EnsureActor(actorId, userId);
        await using var db = await CreateDbContextAsync(tenantId, userId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entity = await LockRequestAsync(db, tenantId, requestId, ct);
        await db.Entry(entity).Collection(x => x.Attachments).LoadAsync(ct);
        var file = PrivateAttachmentFile.Validate(request.FileName, request.ContentType, request.Content);
        var hash = file.Sha256;
        var attachment = entity.Attachments.SingleOrDefault(x => x.Sha256 == hash);
        if (attachment is null)
        {
            attachment = entity.AddAttachment(actorId, request.FileName, request.ContentType, request.Content);
            // El documento existe y el dominio ya generó el Id. Registrar el adjunto como nuevo.
            db.ExpenseApprovalAttachments.Add(attachment);
            db.ExpenseApprovalAttachmentContents.Add(new ExpenseApprovalAttachmentContent(tenantId, attachment.Id, request.Content));
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct); return attachment;
    }

    public async Task<ExpenseApprovalAttachmentFileDto> GetAttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(ct);
        await using var db = await CreateDbContextAsync(tenantId, userId, ct);
        var attachment = await db.ExpenseApprovalAttachments.AsNoTracking().SingleOrDefaultAsync(
            x => x.ExpenseApprovalRequestId == requestId && x.Id == attachmentId, ct)
            ?? throw new DomainException("El comprobante no existe en esta empresa o solicitud.");
        var payload = await db.ExpenseApprovalAttachmentContents.AsNoTracking().SingleOrDefaultAsync(
            x => x.AttachmentId == attachment.Id, ct)
            ?? throw new DomainException("El contenido del comprobante no está disponible.");
        return new ExpenseApprovalAttachmentFileDto(attachment.FileName, attachment.ContentType, payload.CopyContent());
    }

    private async Task<ExpenseApprovalRequest> DecideAsync(Guid id, Guid actorId, DecideExpenseApprovalRequest request,
        DateTimeOffset nowUtc, bool approve, CancellationToken ct)
    {
        var (tenantId, userId) = await EnsureAccessAsync(ct);
        EnsureActor(actorId, userId);
        await using var db = await CreateDbContextAsync(tenantId, userId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entity = await LockRequestAsync(db, tenantId, id, ct);
        if (approve) entity.Approve(actorId, request.Note, request.ExpectedRevision, nowUtc);
        else entity.Reject(actorId, request.Note ?? string.Empty, request.ExpectedRevision, nowUtc);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return entity;
    }

    private async Task<ExpenseApprovalRequest> LockRequestAsync(StoreDbContext db, Guid tenantId, Guid id, CancellationToken ct) =>
        await db.ExpenseApprovalRequests.FromSqlInterpolated($"SELECT * FROM ExpenseApprovalRequests WHERE TenantId = {tenantId} AND Id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw new DomainException("La solicitud de gasto no existe en esta empresa.");

    private static async Task LockTenantAsync(StoreDbContext db, Guid tenantId, CancellationToken ct) =>
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException("La empresa activa no existe.");

    private async Task<(Guid TenantId, Guid UserId)> EnsureAccessAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var userId = tenantContext.CurrentUserId ?? throw new TenantAccessException("Inicia sesión para gestionar solicitudes de gasto.");
        await tenantAccess.EnsureCanOperateAsync(tenantId, userId, ct);
        return (tenantId, userId);
    }

    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var db = await contextFactory.CreateDbContextAsync(ct); db.CurrentTenantId = tenantId; db.CurrentUserId = userId; return db;
    }

    private static void EnsureActor(Guid actorId, Guid userId)
    {
        if (actorId == Guid.Empty || actorId != userId) throw new TenantAccessException("El usuario activo no coincide con el responsable de la solicitud.");
    }
}
