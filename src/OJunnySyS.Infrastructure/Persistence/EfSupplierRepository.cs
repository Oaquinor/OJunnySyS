using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfSupplierRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : ISupplierRepository
{
    public async Task<IReadOnlyList<Supplier>> SearchSuppliersAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await Filter(db.Suppliers.AsNoTracking(), query, includeInactive: false)
            .OrderBy(x => x.Name).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Supplier>> GetSuppliersPageAsync(string? query, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var size = Math.Clamp(pageSize, 1, 100);
        return await Filter(db.Suppliers.AsNoTracking(), query, includeInactive).OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((Math.Max(1, page) - 1) * size).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<int> CountSuppliersAsync(string? query, bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await Filter(db.Suppliers.AsNoTracking(), query, includeInactive).CountAsync(cancellationToken);
    }

    public async Task<Supplier?> GetSupplierAsync(Guid supplierId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(supplier => supplier.Id == supplierId, cancellationToken);
    }

    public async Task<SupplierCatalogSummaryDto> GetSupplierCatalogSummaryAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var suppliers = db.Suppliers.AsNoTracking();
        var active = await suppliers.CountAsync(x => x.IsActive, cancellationToken);
        var inactive = await suppliers.CountAsync(x => !x.IsActive, cancellationToken);
        return new SupplierCatalogSummaryDto(active, inactive);
    }

    public async Task<Supplier> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var supplier = new Supplier(tenantId, request.Name, request.TaxIdentifier, request.Email, request.Phone, request.Notes);
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (supplier.TaxIdentifier is not null && await db.Suppliers.AnyAsync(x => x.TaxIdentifier == supplier.TaxIdentifier, cancellationToken))
            throw new DomainException("Ya existe un proveedor con ese identificador fiscal.");
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(cancellationToken);
        return supplier;
    }

    public async Task<Supplier> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El proveedor no existe o está inactivo.");
        if (supplier.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo.");
        supplier.UpdateContact(request.Name, request.TaxIdentifier, request.Email, request.Phone, request.Notes);
        if (supplier.TaxIdentifier is not null && await db.Suppliers.AnyAsync(x => x.Id != supplierId && x.TaxIdentifier == supplier.TaxIdentifier, cancellationToken))
            throw new DomainException("Ya existe un proveedor con ese identificador fiscal.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo."); }
        return supplier;
    }

    public async Task<Supplier> DeactivateSupplierAsync(Guid supplierId, long expectedRevision, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El proveedor no existe o ya está inactivo.");
        if (supplier.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo.");
        supplier.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo."); }
        return supplier;
    }

    public async Task<Supplier> SetSupplierActiveAsync(Guid supplierId, SetSupplierActiveRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken)
            ?? throw new DomainException("El proveedor no existe en la empresa activa.");
        if (supplier.Revision != request.ExpectedRevision)
            throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo.");
        if (request.IsActive) supplier.Activate(); else supplier.Deactivate();
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El proveedor fue modificado por otra persona. Recarga la lista e inténtalo de nuevo."); }
        return supplier;
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private static IQueryable<Supplier> Filter(IQueryable<Supplier> suppliers, string? query, bool includeInactive)
    {
        if (!includeInactive) suppliers = suppliers.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            suppliers = suppliers.Where(x => x.Name.Contains(term) || x.Email.Contains(term)
                || (x.TaxIdentifier != null && x.TaxIdentifier.Contains(term)) || x.Phone.Contains(term));
        }
        return suppliers;
    }
}
