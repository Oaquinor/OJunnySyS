using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPlatformManagementRepository(
    StoreDbContext db,
    ITenantContext tenantContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager) : IPlatformManagementRepository
{
    public async Task<IReadOnlyList<(Tenant Tenant, int UserCount)>> GetTenantsAsync(CancellationToken cancellationToken = default)
    {
        var tenants = await db.Tenants.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        var counts = await db.Users.Where(x => x.TenantId != null).GroupBy(x => x.TenantId!.Value)
            .Select(x => new { TenantId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);
        return tenants.Select(x => (x, counts.GetValueOrDefault(x.Id))).ToArray();
    }

    public async Task<IReadOnlyList<TenantPlan>> GetPlansAsync(CancellationToken cancellationToken = default) =>
        await db.TenantPlans.AsNoTracking().OrderBy(x => x.MonthlyPrice).ThenBy(x => x.Name).ToListAsync(cancellationToken);

    public async Task<TenantPlan> SavePlanAsync(Guid? planId, TenantPlan plan, CancellationToken cancellationToken = default)
    {
        if (planId is null)
        {
            if (await db.TenantPlans.AnyAsync(x => x.Code == plan.Code, cancellationToken))
                throw new DomainException("Ese código ya existe. Edita el plan existente desde el catálogo.");
            db.TenantPlans.Add(plan);
            await db.SaveChangesAsync(cancellationToken);
            return plan;
        }

        var existing = await db.TenantPlans.SingleOrDefaultAsync(x => x.Id == planId, cancellationToken)
            ?? throw new DomainException("No se encontró el plan que intentas editar.");
        if (!string.Equals(existing.Code, plan.Code, StringComparison.Ordinal))
            throw new DomainException("El código de un plan no se puede cambiar después de crearlo.");
        existing.Update(plan.Name, plan.MonthlyPrice, plan.CurrencyCode, plan.IsAvailable);
        await db.SaveChangesAsync(cancellationToken);
        return existing;
    }

    public async Task<Tenant> CreateTenantAsync(Tenant tenant, string administratorName, string administratorEmail, string initialPassword, CancellationToken cancellationToken = default)
    {
        db.CurrentUserId = tenantContext.CurrentUserId;
        if (await db.Tenants.AnyAsync(x => x.Slug == tenant.Slug, cancellationToken)) throw new DomainException("Ese identificador de empresa ya está ocupado.");
        if (await userManager.FindByEmailAsync(administratorEmail.Trim()) is not null) throw new DomainException("Ese correo ya tiene una cuenta en la plataforma.");
        if (!await roleManager.RoleExistsAsync(AppRoles.Administrator)) throw new InvalidOperationException("El rol de administrador de empresa no está inicializado.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.CurrentTenantId = tenant.Id;
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync(cancellationToken);
        db.PosRegisters.Add(new PosRegister(tenant.Id, "MAIN", "Caja principal", warehouse.Id));
        await db.SaveChangesAsync(cancellationToken);
        await ChartAccountDefaults.EnsureAsync(db, tenant.Id, cancellationToken);
        await TenantPaymentMethodDefaults.EnsureAsync(db, tenant.Id, cancellationToken);

        var user = new ApplicationUser
        {
            UserName = administratorEmail.Trim(),
            Email = administratorEmail.Trim(),
            DisplayName = administratorName.Trim(),
            TenantId = tenant.Id,
            EmailConfirmed = false,
            MustChangePassword = true,
            LockoutEnabled = true
        };
        var createResult = await userManager.CreateAsync(user, initialPassword);
        if (!createResult.Succeeded) throw new DomainException(string.Join(" ", createResult.Errors.Select(x => x.Description)));
        var roleResult = await userManager.AddToRoleAsync(user, AppRoles.Administrator);
        if (!roleResult.Succeeded) throw new InvalidOperationException(string.Join(" ", roleResult.Errors.Select(x => x.Description)));
        await transaction.CommitAsync(cancellationToken);
        return tenant;
    }

    public async Task<Tenant> UpdateTenantStatusAsync(Guid tenantId, TenantStatus status, string? planCode = null, CancellationToken cancellationToken = default)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
            ?? throw new DomainException("No se encontró la empresa seleccionada.");
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        if (status == TenantStatus.Suspended) tenant.Suspend();
        else if (status == TenantStatus.Active)
        {
            var selectedPlanCode = planCode?.Trim().ToLowerInvariant() ?? tenant.PlanCode;
            if (!await db.TenantPlans.AnyAsync(x => x.Code == selectedPlanCode && x.IsAvailable, cancellationToken))
                throw new DomainException("Selecciona un plan disponible del catálogo antes de activar la empresa.");
            tenant.Activate(selectedPlanCode);
        }
        else throw new DomainException("Solo se puede suspender o activar desde este panel.");
        await db.SaveChangesAsync(cancellationToken);
        return tenant;
    }
}
