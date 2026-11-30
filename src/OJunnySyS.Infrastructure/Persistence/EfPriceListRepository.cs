using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPriceListRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IPriceListRepository
{
    public async Task<IReadOnlyList<PriceListDto>> GetAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var lists = db.PriceLists.AsNoTracking().AsQueryable();
        if (!includeInactive) lists = lists.Where(x => x.IsActive);
        return await lists.OrderBy(x => x.Name)
            .Select(x => new PriceListDto(x.Id, x.Name, x.Description, x.IsActive, x.Revision,
                db.ProductPrices.Count(price => price.PriceListId == x.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedPriceListProductsDto> GetProductsAsync(Guid priceListId, string? query, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var list = await db.PriceLists.AsNoTracking().SingleOrDefaultAsync(x => x.Id == priceListId, cancellationToken)
            ?? throw new DomainException("La lista de precios no existe en esta empresa.");
        var products = from product in db.Products.AsNoTracking()
                       where product.IsActive
                       join price in db.ProductPrices.AsNoTracking().Where(x => x.PriceListId == priceListId)
                           on new { product.TenantId, ProductId = product.Id } equals new { price.TenantId, price.ProductId } into prices
                       from price in prices.DefaultIfEmpty()
                       select new { product.Id, product.Sku, product.Name, product.UnitPrice, OverridePrice = (decimal?)price.UnitPrice };
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            products = products.Where(x => x.Name.Contains(term) || x.Sku.Contains(term));
        }
        var total = await products.CountAsync(cancellationToken);
        var items = await products.OrderBy(x => x.Name).ThenBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new PriceListProductDto(x.Id, x.Sku, x.Name, x.UnitPrice, x.OverridePrice ?? x.UnitPrice, x.OverridePrice))
            .ToListAsync(cancellationToken);
        return new PagedPriceListProductsDto(list.Id, list.Name, items, page, pageSize, total);
    }

    public async Task<PriceListDto> CreateAsync(CreatePriceListRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        var list = new PriceList(tenantId, request.Name, request.Description);
        if (await db.PriceLists.AnyAsync(x => x.NormalizedName == list.NormalizedName, cancellationToken))
            throw new DomainException("Ya existe una lista de precios con ese nombre.");
        db.PriceLists.Add(list);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex)) { throw new DomainException("Ya existe una lista de precios con ese nombre."); }
        return await MapAsync(db, list, cancellationToken);
    }

    public async Task<PriceListDto> UpdateAsync(Guid id, UpdatePriceListRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var list = await db.PriceLists.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("La lista de precios no existe en esta empresa.");
        list.Rename(request.Name, request.Description, request.ExpectedRevision);
        if (await db.PriceLists.AnyAsync(x => x.Id != id && x.NormalizedName == list.NormalizedName, cancellationToken))
            throw new DomainException("Ya existe una lista de precios con ese nombre.");
        await SaveWithConcurrencyAsync(db, cancellationToken);
        return await MapAsync(db, list, cancellationToken);
    }

    public async Task<PriceListDto> SetActiveAsync(Guid id, SetPriceListActiveRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var list = await db.PriceLists.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("La lista de precios no existe en esta empresa.");
        if (!request.IsActive && await db.PosRegisters.AnyAsync(x => x.DefaultPriceListId == id, cancellationToken))
            throw new DomainException("Asigna otra lista o precio general a los terminales antes de desactivar esta lista.");
        list.SetActive(request.IsActive, request.ExpectedRevision);
        await SaveWithConcurrencyAsync(db, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapAsync(db, list, cancellationToken);
    }

    public async Task<PriceListDto> SetProductPriceAsync(Guid priceListId, Guid productId, SetProductPriceRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var list = await db.PriceLists.SingleOrDefaultAsync(x => x.Id == priceListId, cancellationToken)
            ?? throw new DomainException("La lista de precios no existe en esta empresa.");
        if (list.Revision != request.ExpectedRevision) throw new ConcurrencyConflictException("La lista de precios cambió en otra sesión. Recarga antes de guardar.");
        if (!await db.Products.AnyAsync(x => x.Id == productId && x.IsActive, cancellationToken))
            throw new DomainException("El producto no existe o está inactivo en esta empresa.");
        var price = await db.ProductPrices.SingleOrDefaultAsync(x => x.PriceListId == priceListId && x.ProductId == productId, cancellationToken);
        if (price is null) db.ProductPrices.Add(new ProductPrice(list.TenantId, list.Id, productId, request.UnitPrice));
        else price.SetUnitPrice(request.UnitPrice);
        list.Touch(request.ExpectedRevision);
        await SaveWithConcurrencyAsync(db, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapAsync(db, list, cancellationToken);
    }

    public async Task<PriceListDto> RemoveProductPriceAsync(Guid priceListId, Guid productId, RemoveProductPriceRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var list = await db.PriceLists.SingleOrDefaultAsync(x => x.Id == priceListId, cancellationToken)
            ?? throw new DomainException("La lista de precios no existe en esta empresa.");
        if (list.Revision != request.ExpectedRevision) throw new ConcurrencyConflictException("La lista de precios cambió en otra sesión. Recarga antes de guardar.");
        var price = await db.ProductPrices.SingleOrDefaultAsync(x => x.PriceListId == priceListId && x.ProductId == productId, cancellationToken);
        if (price is null) return await MapAsync(db, list, cancellationToken);
        db.ProductPrices.Remove(price);
        list.Touch(request.ExpectedRevision);
        await SaveWithConcurrencyAsync(db, cancellationToken);
        return await MapAsync(db, list, cancellationToken);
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

    private static async Task<PriceListDto> MapAsync(StoreDbContext db, PriceList list, CancellationToken cancellationToken) =>
        new(list.Id, list.Name, list.Description, list.IsActive, list.Revision,
            await db.ProductPrices.CountAsync(x => x.PriceListId == list.Id, cancellationToken));

    private static async Task SaveWithConcurrencyAsync(StoreDbContext db, CancellationToken cancellationToken)
    {
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("La lista de precios cambió en otra sesión. Recarga antes de guardar."); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex)) { throw new ConcurrencyConflictException("El precio del producto ya fue actualizado. Recarga la lista antes de guardar."); }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true ||
        exception.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true;
}
