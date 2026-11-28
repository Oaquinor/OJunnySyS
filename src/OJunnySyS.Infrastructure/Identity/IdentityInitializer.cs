using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Application.Contracts;
using System.Security.Claims;

namespace OJunnySyS.Infrastructure.Identity;

public static class IdentityInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("IdentityInitializer");
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<StoreDbContext>>();
        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == TenantDefaults.LocalDemoTenantId, ct);
        if (tenant is null)
        {
            tenant = new Tenant("Ojunny Demo", TenantDefaults.LocalDemoTenantSlug,
                configuration["BootstrapAdmin:Email"] ?? "admin@ojunny.local", "America/Santo_Domingo");
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(ct);
        }
        db.CurrentTenantId = tenant.Id;
        var warehouse = await db.Warehouses.SingleOrDefaultAsync(x => x.Code == "MAIN", ct);
        if (warehouse is null)
        {
            warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
            db.Warehouses.Add(warehouse);
            await db.SaveChangesAsync(ct);
        }
        if (!await db.PosRegisters.AnyAsync(x => x.Code == "MAIN", ct))
        {
            db.PosRegisters.Add(new PosRegister(tenant.Id, "MAIN", "Caja principal", warehouse.Id));
            await db.SaveChangesAsync(ct);
        }
        await ChartAccountDefaults.EnsureAsync(db, tenant.Id, ct);
        await TenantPaymentMethodDefaults.EnsureAsync(db, tenant.Id, ct);

        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded) throw new InvalidOperationException($"No se pudo crear el rol {role}: {string.Join("; ", result.Errors.Select(x => x.Description))}");
            }
        }

        foreach (var roleName in AppRoles.All.Where(x => x != AppRoles.PlatformAdministrator))
        {
            var role = await roleManager.FindByNameAsync(roleName)
                ?? throw new InvalidOperationException($"El rol {roleName} no está inicializado.");
            var currentClaims = await roleManager.GetClaimsAsync(role);
            foreach (var staleClaim in currentClaims.Where(x => x.Type == TenantPermissions.ClaimType))
            {
                var remove = await roleManager.RemoveClaimAsync(role, staleClaim);
                if (!remove.Succeeded) throw new InvalidOperationException($"No se pudieron actualizar los permisos del rol {roleName}.");
            }
            foreach (var permission in TenantPermissions.ForBuiltInRole(roleName))
            {
                var add = await roleManager.AddClaimAsync(role, new Claim(TenantPermissions.ClaimType, permission));
                if (!add.Succeeded) throw new InvalidOperationException($"No se pudieron actualizar los permisos del rol {roleName}.");
            }
        }

        var email = configuration["BootstrapAdmin:Email"]?.Trim();
        var password = configuration["BootstrapAdmin:Password"];
        var displayName = configuration["BootstrapAdmin:DisplayName"]?.Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No se configuró BootstrapAdmin. Los roles existen, pero no se creó una cuenta inicial.");
            return;
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = displayName ?? email, TenantId = tenant.Id };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded) throw new InvalidOperationException($"No se pudo crear el administrador inicial: {string.Join("; ", result.Errors.Select(x => x.Description))}");
        }

        if (user.TenantId is null)
        {
            user.TenantId = tenant.Id;
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded) throw new InvalidOperationException($"No se pudo asociar el administrador con la empresa de demostración: {string.Join("; ", updateResult.Errors.Select(x => x.Description))}");
        }

        if (!await userManager.IsInRoleAsync(user, AppRoles.Administrator))
        {
            var result = await userManager.AddToRoleAsync(user, AppRoles.Administrator);
            if (!result.Succeeded) throw new InvalidOperationException($"No se pudo asignar el rol administrador: {string.Join("; ", result.Errors.Select(x => x.Description))}");
        }
        if (!await userManager.IsInRoleAsync(user, AppRoles.PlatformAdministrator))
        {
            var result = await userManager.AddToRoleAsync(user, AppRoles.PlatformAdministrator);
            if (!result.Succeeded) throw new InvalidOperationException($"No se pudo asignar el rol administrador de plataforma: {string.Join("; ", result.Errors.Select(x => x.Description))}");
        }
    }
}
