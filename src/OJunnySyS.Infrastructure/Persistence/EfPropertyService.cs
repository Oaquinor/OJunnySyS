using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.RealEstate;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPropertyService(IDbContextFactory<StoreDbContext> factory, ITenantContext scope,
    ITenantAccessGuard guard, IBusinessClock clock) : IPropertyService
{
    private async Task Check(StoreDbContext db)
    {
        var tenant = scope.GetRequiredTenantId();
        var actor = scope.CurrentUserId ?? throw new DomainException("Inicia sesión para gestionar inmuebles.");
        db.CurrentTenantId = tenant;
        db.CurrentUserId = actor;
        await guard.EnsureCanOperateAsync(tenant, actor, default);
        if (!await TenantPermissionQueries.UsersWithPermission(db, tenant, TenantPermissions.PropertyManage, clock.UtcNow).AnyAsync(x => x.Id == actor))
            throw new DomainException("No tienes acceso a Bienes raíces.");
    }

    public async Task<PropertyBoard> LoadAsync(string? query)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        var properties = db.PropertyListings.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            properties = properties.Where(x => x.Code.Contains(term) || x.Title.Contains(term) || x.Location.Contains(term));
        }
        var listings = await properties.OrderByDescending(x => x.CreatedAtUtc).Take(101).ToListAsync();
        var visitIds = listings.Where(x => x.VisitCustomerId.HasValue).Select(x => x.VisitCustomerId!.Value).Distinct().ToArray();
        var names = await db.Customers.AsNoTracking().Where(x => visitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.FullName);
        var contacts = await db.Customers.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.FirstName).ThenBy(x => x.Id)
            .Take(100).Select(x => new VisitContact(x.Id, x.FullName)).ToListAsync();
        return new(listings.Take(100).Select(x => new PropertyCard(x, x.VisitCustomerId is { } id ? names.GetValueOrDefault(id) : null)).ToArray(),
            contacts, await db.Tenants.Where(x => x.Id == scope.GetRequiredTenantId()).Select(x => x.CurrencyCode).SingleAsync(), listings.Count > 100);
    }

    public async Task RegisterAsync(string code, string title, string location, ListingIntent intent, decimal amount)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        var entity = new PropertyListing(scope.GetRequiredTenantId(), code, title, location, intent, amount);
        if (await db.PropertyListings.AnyAsync(x => x.Code == entity.Code))
            throw new DomainException("Ya hay un inmueble con ese código.");
        db.PropertyListings.Add(entity);
        await SaveAsync(db);
    }

    public Task SetAvailabilityAsync(Guid id, long revision, bool available) =>
        ChangeAsync(id, revision, (_, x) => { x.SetAvailability(available); return Task.CompletedTask; });

    public Task ClearVisitAsync(Guid id, long revision) =>
        ChangeAsync(id, revision, (_, x) => { x.ClearVisit(); return Task.CompletedTask; });

    public Task ScheduleVisitAsync(Guid id, long revision, Guid customerId, DateOnly date, TimeOnly time) =>
        ChangeAsync(id, revision, async (db, x) =>
        {
            if (!await db.Customers.AnyAsync(c => c.Id == customerId && c.IsActive))
                throw new DomainException("Selecciona un cliente activo de esta empresa.");
            x.ScheduleVisit(customerId, date, time, clock.ToBusinessTime(clock.UtcNow).DateTime);
        });

    private async Task ChangeAsync(Guid id, long revision, Func<StoreDbContext, PropertyListing, Task> change)
    {
        await using var db = await factory.CreateDbContextAsync();
        await Check(db);
        var property = await db.PropertyListings.SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new DomainException("Inmueble no disponible.");
        if (property.Revision != revision) throw new DomainException("El inmueble cambió. Actualiza y vuelve a intentar.");
        await change(db, property);
        await SaveAsync(db);
    }

    private static async Task SaveAsync(StoreDbContext db)
    {
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { throw new DomainException("El inmueble cambió. Actualiza y vuelve a intentar."); }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true)
        { throw new DomainException("Ya hay un inmueble con ese código."); }
    }
}
