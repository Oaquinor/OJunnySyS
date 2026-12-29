using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfFixedAssetRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext, ITenantAccessGuard? guard = null) : IFixedAssetRepository
{
    public async Task<IReadOnlyList<FixedAssetDto>> SearchAsync(string? search, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = db.FixedAssets.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term)
                || x.Category.Contains(term) || x.Location.Contains(term));
        }

        return await query.OrderByDescending(x => x.IsActive).ThenBy(x => x.Code)
            .Take(250).Select(x => ToDto(x)).ToArrayAsync(cancellationToken);
    }

    public async Task<FixedAssetSummaryDto> GetSummaryAsync(string? search, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = db.FixedAssets.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term)
                || x.Category.Contains(term) || x.Location.Contains(term));
        }

        var summary = await query.GroupBy(_ => 1)
            .Select(group => new FixedAssetSummaryDto(
                group.Count(),
                group.Count(x => x.IsActive),
                group.Sum(x => x.IsActive ? x.AcquisitionCost : 0m)))
            .SingleOrDefaultAsync(cancellationToken);

        return summary ?? new FixedAssetSummaryDto(0, 0, 0m);
    }

    public async Task<FixedAssetDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var asset = await db.FixedAssets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        return asset is null ? null : ToDto(asset);
    }

    public async Task<FixedAssetDto> CreateAsync(CreateFixedAssetRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        var asset = new FixedAsset(tenantId, request.Code, request.Name, request.Category, request.AcquiredOn,
            request.AcquisitionCost, request.ResidualValue, request.UsefulLifeMonths, request.Location, request.SourceReference);
        db.FixedAssets.Add(asset);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ToDto(asset);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new DomainException("Ya existe un activo con ese código en esta empresa.");
        }
    }

    public async Task<FixedAssetDto?> UpdateAsync(Guid id, UpdateFixedAssetRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        _ = await db.QueryTenantLock(db.CurrentTenantId!.Value).SingleAsync(cancellationToken);
        var asset = await LockAssetAsync(db, id, cancellationToken);
        if (asset is null) return null;
        if (await db.FixedAssetApprovals.AnyAsync(x => x.AssetId == id, cancellationToken))
            throw new DomainException("La base contable está aprobada; no se permite editar ni desactivar hasta disponer de un procedimiento de corrección.");

        asset.Revise(request.Code, request.Name, request.Category, request.AcquiredOn, request.AcquisitionCost,
            request.ResidualValue, request.UsefulLifeMonths, request.Location, request.SourceReference, request.ExpectedRevision);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return ToDto(asset);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("El activo cambió en otra sesión. Recarga antes de guardar.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new DomainException("Ya existe un activo con ese código en esta empresa.");
        }
    }

    public async Task<FixedAssetDto?> SetActiveAsync(Guid id, SetFixedAssetActiveRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        _ = await db.QueryTenantLock(db.CurrentTenantId!.Value).SingleAsync(cancellationToken);
        var asset = await LockAssetAsync(db, id, cancellationToken);
        if (asset is null) return null;
        if (await db.FixedAssetApprovals.AnyAsync(x => x.AssetId == id, cancellationToken))
            throw new DomainException("La base contable está aprobada; no se permite editar ni desactivar hasta disponer de un procedimiento de corrección.");
        asset.SetActive(request.IsActive, request.ExpectedRevision);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return ToDto(asset);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("El activo cambió en otra sesión. Recarga antes de guardar.");
        }
    }

    public async Task<FixedAssetApprovalDto?> GetApprovalAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        await EnsureApproverAsync(db, ct);
        var approval = await db.FixedAssetApprovals.AsNoTracking().SingleOrDefaultAsync(x => x.AssetId == id, ct);
        return approval is null ? null : ApprovalDto(approval);
    }

    public async Task<FixedAssetApprovalDto> ApproveAsync(Guid id, ApproveFixedAssetRequest request, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        await EnsureApproverAsync(db, ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var tenant = db.CurrentTenantId!.Value;
        // Serialize competing approvals for the same source even across different assets.
        _ = await db.QueryTenantLock(tenant).SingleAsync(ct);
        var asset = await LockAssetAsync(db, id, ct) ?? throw new DomainException("Activo no disponible.");
        if (await db.FixedAssetApprovals.AnyAsync(x => x.AssetId == id || x.AcquisitionJournalId == request.AcquisitionJournalId, ct))
            throw new DomainException("El activo o asiento de adquisición ya tiene una aprobación.");
        var journal = await db.JournalEntries.FromSqlInterpolated($"SELECT * FROM JournalEntries WHERE TenantId={tenant} AND Id={request.AcquisitionJournalId} FOR UPDATE")
            .Include(x => x.Lines).SingleOrDefaultAsync(ct) ?? throw new DomainException("Asiento de adquisición no disponible.");
        var accounts = new Dictionary<Guid, ChartAccount>();
        foreach (var accountId in new[] { request.AcquisitionAccountId, request.AccumulatedAccountId, request.ExpenseAccountId }.Distinct().Order())
        {
            var account = await db.ChartAccounts.FromSqlInterpolated($"SELECT * FROM ChartAccounts WHERE TenantId={tenant} AND Id={accountId} FOR UPDATE").SingleOrDefaultAsync(ct)
                ?? throw new DomainException("Cuenta no disponible.");
            accounts.Add(account.Id, account);
        }
        await EnsureApproverAsync(db, ct);
        var basis = FixedAssetAccountingBasis.ValidateCandidate(asset, request.ExpectedRevision, journal,
            accounts[request.AcquisitionAccountId], accounts[request.AccumulatedAccountId], accounts[request.ExpenseAccountId],
            request.StartDate, request.ConfirmedStraightLineFullMonth, request.ConfirmedContraAsset);
        var approval = new FixedAssetApproval(basis, db.CurrentUserId!.Value);
        db.FixedAssetApprovals.Add(approval);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex)) { throw new DomainException("El activo o asiento de adquisición ya tiene una aprobación."); }
        return ApprovalDto(approval);
    }

    private async Task EnsureApproverAsync(StoreDbContext db, CancellationToken ct)
    {
        if (guard is null || tenantContext.CurrentUserId is not { } actor || actor == Guid.Empty)
            throw new TenantAccessException("Inicia sesión para consultar o aprobar la base contable.");
        db.CurrentUserId = actor;
        await guard.EnsureCanOperateAsync(db.CurrentTenantId!.Value, actor, ct);
        if (!await TenantPermissionQueries.UsersWithPermission(db, db.CurrentTenantId.Value, TenantPermissions.AccountingManage, DateTimeOffset.UtcNow).AnyAsync(x => x.Id == actor, ct))
            throw new TenantAccessException("No tienes permiso vigente de contabilidad.");
    }

    private static Task<FixedAsset?> LockAssetAsync(StoreDbContext db, Guid id, CancellationToken ct) =>
        db.FixedAssets.FromSqlInterpolated($"SELECT * FROM FixedAssets WHERE TenantId={db.CurrentTenantId!.Value} AND Id={id} FOR UPDATE").SingleOrDefaultAsync(ct);

    private static FixedAssetApprovalDto ApprovalDto(FixedAssetApproval x) => new(x.Id, x.AssetId, x.AssetRevision, x.AcquisitionJournalId,
        x.AcquisitionAccountId, x.AccumulatedAccountId, x.ExpenseAccountId, x.StartDate, x.Cost, x.Residual, x.LifeMonths,
        x.ApprovedBy, x.ApprovedAtUtc, x.Method);

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken ct)
    {
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantContext.GetRequiredTenantId();
        return db;
    }

    private static FixedAssetDto ToDto(FixedAsset x) => new(x.Id, x.Code, x.Name, x.Category, x.AcquiredOn,
        x.AcquisitionCost, x.ResidualValue, x.UsefulLifeMonths, x.Location, x.SourceReference, x.IsActive, x.Revision);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
        || exception.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true;
}
