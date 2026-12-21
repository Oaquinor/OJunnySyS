using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Restaurant;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfSalesRepository
{
    private Task RequireRecipeAccessAsync(StoreDbContext db) =>
        PosActorAuthorization.RequireCanUseAsync(db, tenantContext, tenantContext.GetRequiredTenantId(), DiningActor,
            businessClock.UtcNow, default, TenantPermissions.PosConfigure);

    public async Task<(IReadOnlyList<DiningProduct> Products, IReadOnlyList<DiningRecipe> Recipes)> RecipeCatalogAsync()
    {
        await using var db = await CreateDbContextAsync(default);
        await RequireRecipeAccessAsync(db);
        var products = await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name)
            .Select(p => new DiningProduct(p.Id, p.DisplayName, p.Sku, p.StockOnHand)).ToListAsync();
        return (products, await db.DiningRecipes.AsNoTracking().Where(r => r.ActiveDishId != null).ToListAsync());
    }

    public async Task SaveRecipeAsync(Guid dish, Guid? expected, IReadOnlyList<RecipePart> parts)
    {
        await using var db = await CreateDbContextAsync(default);
        await RequireRecipeAccessAsync(db);
        var tenant = tenantContext.GetRequiredTenantId();
        var next = parts.Count == 0 ? null : new DiningRecipe(tenant, dish, parts);
        await using var tx = await db.Database.BeginTransactionAsync();
        var recipes = await db.DiningRecipes.FromSqlInterpolated($"SELECT * FROM DiningRecipes WHERE TenantId = {tenant} AND ActiveDishId IS NOT NULL FOR UPDATE").ToListAsync();
        var old = recipes.SingleOrDefault(r => r.DishId == dish);
        if (old?.Id != expected) throw new DomainException("Otra sesión modificó la receta. Recarga la ficha.");
        if (next != null)
        {
            var ids = parts.Select(p => p.ProductId).Append(dish).ToArray();
            if (await db.Products.CountAsync(p => ids.Contains(p.Id) && p.IsActive) != ids.Length)
                throw new DomainException("Elige productos activos de esta empresa.");
            if (recipes.Any(r => parts.Any(p => p.ProductId == r.DishId) || r.Parts().Any(p => p.ProductId == dish)))
                throw new DomainException("No se permiten recetas anidadas.");
        }
        if (old != null)
        {
            old.Archive();
            await db.SaveChangesAsync();
        }
        if (next != null)
        {
            db.DiningRecipes.Add(next);
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
    }
}
