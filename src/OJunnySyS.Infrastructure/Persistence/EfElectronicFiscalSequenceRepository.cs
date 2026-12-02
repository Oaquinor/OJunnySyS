using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfElectronicFiscalSequenceRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess) : IElectronicFiscalSequenceRepository
{
    public async Task<IReadOnlyList<ElectronicFiscalSequence>> GetAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.ElectronicFiscalSequences.AsNoTracking().OrderBy(x => x.DocumentType)
            .ThenBy(x => x.FirstNumber).ToListAsync(cancellationToken);
    }

    public async Task<ElectronicFiscalSequence> CreateAsync(CreateElectronicFiscalSequenceRequest request,
        CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La empresa activa no existe.");

        var sequence = new ElectronicFiscalSequence(tenantId, request.DocumentType, request.FirstNumber,
            request.LastNumber, request.ValidThrough);
        var existing = await db.ElectronicFiscalSequences.FromSqlInterpolated(
                $"SELECT * FROM ElectronicFiscalSequences WHERE TenantId = {tenantId} AND DocumentType = {sequence.DocumentType} FOR UPDATE")
            .IgnoreQueryFilters().ToListAsync(cancellationToken);
        if (existing.Any(x => request.FirstNumber <= x.LastNumber && request.LastNumber >= x.FirstNumber))
            throw new DomainException("El rango se cruza con una secuencia e-NCF de este tipo. Los folios autorizados no se reutilizan.");

        db.ElectronicFiscalSequences.Add(sequence);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return sequence;
    }

    public async Task<ElectronicFiscalSequence> DeactivateAsync(Guid id, long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        var sequence = await db.ElectronicFiscalSequences.FromSqlInterpolated(
                $"SELECT * FROM ElectronicFiscalSequences WHERE TenantId = {tenantId} AND Id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El rango e-NCF no existe en esta empresa.");
        if (sequence.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El rango e-NCF cambió en otra sesión. Actualiza la página e inténtalo de nuevo.");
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
