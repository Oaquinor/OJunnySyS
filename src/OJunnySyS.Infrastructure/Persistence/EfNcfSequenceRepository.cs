using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfNcfSequenceRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : INcfSequenceRepository
{
    public async Task<IReadOnlyList<NcfSequence>> GetAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.NcfSequences.AsNoTracking().OrderBy(x => x.Type).ThenBy(x => x.FirstNumber).ToListAsync(cancellationToken);
    }

    public async Task<NcfSequence> CreateAsync(CreateNcfSequenceRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");

        var sequence = new NcfSequence(tenantId, request.Type, request.FirstNumber, request.LastNumber, request.ValidThrough);
        var existing = await db.NcfSequences.FromSqlInterpolated($"SELECT * FROM NcfSequences WHERE TenantId = {tenantId} AND Type = {sequence.Type} FOR UPDATE")
            .IgnoreQueryFilters().ToListAsync(cancellationToken);
        if (existing.Any(x => request.FirstNumber <= x.LastNumber && request.LastNumber >= x.FirstNumber))
            throw new DomainException("El rango se cruza con una secuencia registrada de este tipo. Los folios asignados no se pueden reutilizar.");

        db.NcfSequences.Add(sequence);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return sequence;
    }

    public async Task<NcfSequence> DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        var sequence = await db.NcfSequences.FromSqlInterpolated($"SELECT * FROM NcfSequences WHERE TenantId = {tenantId} AND Id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La secuencia fiscal no existe en esta empresa.");
        sequence.Deactivate();
        await db.SaveChangesAsync(cancellationToken);
        return sequence;
    }

    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}
