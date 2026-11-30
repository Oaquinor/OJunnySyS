using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPosRegisterRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IPosRegisterRepository
{
    public async Task<IReadOnlyList<PosRegister>> GetRegistersAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        IQueryable<PosRegister> registers = db.PosRegisters.AsNoTracking().Include(x => x.AuthorizedUsers);
        if (!includeInactive) registers = registers.Where(x => x.IsActive);
        return await registers.AsSplitQuery().OrderBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PosRegister>> GetAccessibleRegistersAsync(CancellationToken cancellationToken = default)
    {
        var userId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para consultar los terminales POS disponibles.");
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.PosRegisters.AsNoTracking().AsSplitQuery().Include(x => x.AuthorizedUsers)
            .Where(x => x.IsActive && (!db.PosRegisterUsers.Any(a => a.RegisterId == x.Id) ||
                                      db.PosRegisterUsers.Any(a => a.RegisterId == x.Id && a.UserId == userId)))
            .OrderBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public async Task<PosRegister> CreateRegisterAsync(string code, string name, Guid warehouseId, Guid? defaultSellerUserId = null, IReadOnlyCollection<Guid>? allowedUserIds = null, Guid? defaultPriceListId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("Selecciona un almacén activo de esta empresa.");
        await ValidateDefaultSellerAsync(db, tenantId, defaultSellerUserId, cancellationToken);
        await ValidateAllowedUsersAsync(db, tenantId, allowedUserIds, cancellationToken);
        await ValidateDefaultPriceListAsync(db, defaultPriceListId, cancellationToken);
        var register = new PosRegister(tenantId, code, name, warehouseId, defaultSellerUserId, defaultPriceListId);
        register.SetAuthorizedUsers(allowedUserIds, register.Revision);
        if (defaultSellerUserId is { } sellerId && allowedUserIds is { Count: > 0 } && !allowedUserIds.Contains(sellerId))
            throw new DomainException("El vendedor predeterminado debe estar habilitado en este terminal.");
        if (await db.PosRegisters.AnyAsync(x => x.Code == register.Code || x.Name == register.Name, cancellationToken))
            throw new DomainException("Ya existe un terminal con ese código o nombre.");
        db.PosRegisters.Add(register);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) { throw new DomainException("Ya existe un terminal con ese código o nombre."); }
        await transaction.CommitAsync(cancellationToken);
        return register;
    }

    public async Task<PosRegister> UpdateRegisterAsync(Guid id, string name, Guid warehouseId, long expectedRevision, Guid? defaultSellerUserId = null, IReadOnlyCollection<Guid>? allowedUserIds = null, Guid? defaultPriceListId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE Id = {id} AND TenantId = {tenantId} FOR UPDATE").Include(x => x.AuthorizedUsers).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El terminal no existe en esta empresa.");
        if (register.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El terminal cambió en otra sesión. Recarga la página antes de guardar.");
        await ValidateDefaultSellerAsync(db, tenantId, defaultSellerUserId, cancellationToken);
        await ValidateAllowedUsersAsync(db, tenantId, allowedUserIds, cancellationToken);
        await ValidateDefaultPriceListAsync(db, defaultPriceListId, cancellationToken);
        if (defaultSellerUserId is { } sellerId && allowedUserIds is { Count: > 0 } && !allowedUserIds.Contains(sellerId))
            throw new DomainException("El vendedor predeterminado debe estar habilitado en este terminal.");
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("Selecciona un almacén activo de esta empresa.");
        if (warehouseId != register.WarehouseId && await db.CashSessions.AnyAsync(x => x.RegisterCode == register.Code && x.Status == CashSessionStatus.Open, cancellationToken))
            throw new DomainException("Cierra el turno de esta terminal antes de cambiar su almacén.");
        register.Rename(name, expectedRevision);
        register.ChangeWarehouse(warehouseId, register.Revision);
        register.SetDefaultSeller(defaultSellerUserId, register.Revision);
        register.SetAuthorizedUsers(allowedUserIds, register.Revision);
        register.SetDefaultPriceList(defaultPriceListId, register.Revision);
        if (await db.PosRegisters.AnyAsync(x => x.Id != id && x.Name == register.Name, cancellationToken))
            throw new DomainException("Ya existe un terminal con ese nombre.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El terminal cambió en otra sesión. Recarga la página antes de guardar."); }
        catch (DbUpdateException) { throw new DomainException("Ya existe un terminal con ese nombre."); }
        await transaction.CommitAsync(cancellationToken);
        return register;
    }

    public async Task<PosRegister> SetRegisterActiveAsync(Guid id, bool isActive, long expectedRevision, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE Id = {id} AND TenantId = {tenantId} FOR UPDATE").Include(x => x.AuthorizedUsers).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El terminal no existe en esta empresa.");
        if (register.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El terminal cambió en otra sesión. Recarga la página antes de guardar.");
        if (!isActive)
        {
            if (await db.CashSessions.AnyAsync(x => x.RegisterCode == register.Code && x.Status == CashSessionStatus.Open, cancellationToken))
                throw new DomainException("Cierra primero el turno abierto de este terminal.");
            if (await db.PosRegisters.CountAsync(x => x.IsActive, cancellationToken) <= 1)
                throw new DomainException("Debe quedar al menos un terminal POS activo.");
        }
        register.SetActive(isActive, expectedRevision);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return register;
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

    private static async Task ValidateDefaultSellerAsync(StoreDbContext db, Guid tenantId, Guid? sellerUserId, CancellationToken cancellationToken)
    {
        if (sellerUserId is null) return;
        _ = await PosSellerAuthorization.RequireActiveSellerNameAsync(db, tenantId, sellerUserId, cancellationToken);
    }

    private static async Task ValidateAllowedUsersAsync(StoreDbContext db, Guid tenantId, IReadOnlyCollection<Guid>? userIds, CancellationToken cancellationToken)
    {
        if (userIds is null or { Count: 0 }) return;
        if (userIds.Count > 500 || userIds.Any(x => x == Guid.Empty) || userIds.Distinct().Count() != userIds.Count)
            throw new DomainException("La lista de usuarios permitidos no es válida.");
        var tenantUsers = await db.Users.CountAsync(x => x.TenantId == tenantId && userIds.Contains(x.Id), cancellationToken);
        if (tenantUsers != userIds.Count) throw new DomainException("Todos los usuarios asignados deben pertenecer a esta empresa.");
    }

    private static async Task ValidateDefaultPriceListAsync(StoreDbContext db, Guid? priceListId, CancellationToken cancellationToken)
    {
        if (priceListId is null) return;
        if (!await db.PriceLists.AnyAsync(x => x.Id == priceListId && x.IsActive, cancellationToken))
            throw new DomainException("La lista de precios predeterminada debe estar activa en esta empresa.");
    }
}
