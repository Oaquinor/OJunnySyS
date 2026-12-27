using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfFixedAssetRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext) : IFixedAssetRepository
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
        var asset = await db.FixedAssets.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (asset is null) return null;

        asset.Revise(request.Code, request.Name, request.Category, request.AcquiredOn, request.AcquisitionCost,
            request.ResidualValue, request.UsefulLifeMonths, request.Location, request.SourceReference, request.ExpectedRevision);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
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
        var asset = await db.FixedAssets.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (asset is null) return null;
        asset.SetActive(request.IsActive, request.ExpectedRevision);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ToDto(asset);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("El activo cambió en otra sesión. Recarga antes de guardar.");
        }
    }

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
