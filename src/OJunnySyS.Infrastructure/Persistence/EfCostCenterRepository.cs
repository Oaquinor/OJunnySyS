using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfCostCenterRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess) : ICostCenterRepository
{
    public async Task<IReadOnlyList<CostCenter>> GetAsync(bool includeInactive, CancellationToken ct = default)
    {
        var (_, db) = await OpenAsync(ct);
        await using (db)
        {
        var query = db.CostCenters.AsNoTracking();
        if (!includeInactive) query = query.Where(x => x.IsActive);
        return await query.OrderBy(x => x.Code).ToListAsync(ct);
        }
    }

    public async Task<CostCenter> CreateAsync(CreateCostCenterRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (tenantId, db) = await OpenAsync(ct);
        await using (db)
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await LockTenantAsync(db, tenantId, ct);
            var center = new CostCenter(tenantId, request.Code, request.Name, request.Description);
            db.CostCenters.Add(center);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { throw new DomainException("Ya existe un centro de costo con ese código en esta empresa."); }
            await tx.CommitAsync(ct);
            return center;
        }
    }

    public async Task<CostCenter> UpdateAsync(Guid id, UpdateCostCenterRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (tenantId, db) = await OpenAsync(ct);
        await using (db)
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await LockTenantAsync(db, tenantId, ct);
            var center = await db.CostCenters.FromSqlInterpolated($"SELECT * FROM CostCenters WHERE TenantId = {tenantId} AND Id = {id} FOR UPDATE")
                .SingleOrDefaultAsync(ct) ?? throw new DomainException("El centro de costo no existe en esta empresa.");
            center.Update(request.Name, request.Description, request.ExpectedRevision);
            await SaveAsync(db, ct);
            await tx.CommitAsync(ct);
            return center;
        }
    }

    public async Task<CostCenter> SetActiveAsync(Guid id, SetCostCenterActiveRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (tenantId, db) = await OpenAsync(ct);
        await using (db)
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await LockTenantAsync(db, tenantId, ct);
            var center = await db.CostCenters.FromSqlInterpolated($"SELECT * FROM CostCenters WHERE TenantId = {tenantId} AND Id = {id} FOR UPDATE")
                .SingleOrDefaultAsync(ct) ?? throw new DomainException("El centro de costo no existe en esta empresa.");
            if (!request.IsActive && center.IsActive && await db.PosRegisters.AnyAsync(x => x.IsActive && x.DefaultCostCenterId == id, ct))
                throw new DomainException("Quita este centro de costo predeterminado de los terminales POS antes de desactivarlo.");
            center.SetActive(request.IsActive, request.ExpectedRevision);
            await SaveAsync(db, ct);
            await tx.CommitAsync(ct);
            return center;
        }
    }

    private async Task<(Guid TenantId, StoreDbContext Context)> OpenAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, ct);
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return (tenantId, db);
    }

    private static async Task LockTenantAsync(StoreDbContext db, Guid tenantId, CancellationToken ct) =>
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException("La empresa activa no existe.");

    private static async Task SaveAsync(StoreDbContext db, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El centro de costo cambió en otra sesión. Recarga antes de continuar."); }
    }
}
