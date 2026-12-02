using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfElectronicFiscalProfileRepository(IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext, ITenantAccessGuard tenantAccess) : IElectronicFiscalProfileRepository
{
    public async Task<ElectronicFiscalProfile?> GetAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        return await db.ElectronicFiscalProfiles.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ElectronicFiscalProfile> SaveAsync(DgiiEnvironment environment, string encryptedCertificate,
        string encryptedPassword, string thumbprint, DateTimeOffset expiresAtUtc, bool productionAuthorized,
        long expectedRevision, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La empresa activa no existe.");

        var profile = await db.ElectronicFiscalProfiles.FromSqlInterpolated(
                $"SELECT * FROM ElectronicFiscalProfiles WHERE TenantId = {tenantId} FOR UPDATE")
            .IgnoreQueryFilters().SingleOrDefaultAsync(cancellationToken);
        if ((profile?.Revision ?? 0) != expectedRevision)
            throw new ConcurrencyConflictException("La configuración fiscal cambió en otra sesión. Recarga la página antes de guardar.");

        if (profile is null)
        {
            profile = new ElectronicFiscalProfile(tenantId, environment, encryptedCertificate, encryptedPassword,
                thumbprint, expiresAtUtc, productionAuthorized);
            db.ElectronicFiscalProfiles.Add(profile);
        }
        else
            profile.Configure(environment, encryptedCertificate, encryptedPassword, thumbprint, expiresAtUtc, productionAuthorized);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return profile;
    }

    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}
