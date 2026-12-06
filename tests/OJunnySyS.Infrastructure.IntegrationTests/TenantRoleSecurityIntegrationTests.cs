using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Domain.Audit;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class TenantRoleSecurityIntegrationTests
{
    [TestMethod]
    public async Task EditingCustomRole_UpdatesClaimsAndInvalidatesMemberSessions()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<StoreDbContext>(options => options.UseMySQL(connectionString));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<StoreDbContext>();

        using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        await db.Database.MigrateAsync();

        var tenant = new Tenant("Empresa prueba de roles", $"role-security-{Guid.NewGuid():N}", $"role-security-{Guid.NewGuid():N}@example.test", "America/Santo_Domingo");
        var tenantId = tenant.Id;
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = userId;
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        var tenantCreationAudit = await db.TenantAuditEvents.AsNoTracking().SingleAsync(x => x.EntityId == tenantId && x.EntityType == nameof(Tenant));
        Assert.AreEqual(userId, tenantCreationAudit.ActorUserId, "La creación de empresa queda asociada al usuario que inicia el alta.");
        Assert.AreEqual(AuditAction.Created, tenantCreationAudit.Action);
        var user = new ApplicationUser
        {
            Id = userId,
            TenantId = tenantId,
            DisplayName = "Usuario de prueba",
            UserName = $"role-security-{userId:N}@example.test",
            Email = $"role-security-{userId:N}@example.test",
            EmailConfirmed = true
        };
        var createUser = await userManager.CreateAsync(user, "StrongTestPass!123");
        Assert.IsTrue(createUser.Succeeded, string.Join("; ", createUser.Errors.Select(x => x.Description)));

        var role = new IdentityRole<Guid> { Id = roleId, Name = TenantRoleIdentity.CustomRoleName(tenantId, roleId) };
        var createRole = await roleManager.CreateAsync(role);
        Assert.IsTrue(createRole.Succeeded, string.Join("; ", createRole.Errors.Select(x => x.Description)));
        foreach (var claim in new[]
        {
            new Claim(TenantPermissions.RoleDisplayNameClaimType, "Consulta"),
            new Claim(TenantRoleIdentity.ActiveClaimType, "true"),
            new Claim(TenantRoleIdentity.RevisionClaimType, "1"),
            new Claim(TenantPermissions.ClaimType, TenantPermissions.ReportsRead)
        })
        {
            var addClaim = await roleManager.AddClaimAsync(role, claim);
            Assert.IsTrue(addClaim.Succeeded, string.Join("; ", addClaim.Errors.Select(x => x.Description)));
        }
        var assigned = await userManager.AddToRoleAsync(user, role.Name!);
        Assert.IsTrue(assigned.Succeeded, string.Join("; ", assigned.Errors.Select(x => x.Description)));
        var previousStamp = await userManager.GetSecurityStampAsync(user);

        var tenantContext = new FixedTenantContext(tenantId, userId);
        var repository = new EfTenantRoleRepository(db, roleManager, userManager, tenantContext, new AllowTenantAccessGuard());
        await repository.UpdateAsync(roleId, new UpdateTenantRoleRequest("Ventas", [TenantPermissions.SalesRead], 1));

        var currentUser = await userManager.FindByIdAsync(userId.ToString("D"));
        Assert.IsNotNull(currentUser);
        var currentStamp = await userManager.GetSecurityStampAsync(currentUser);
        Assert.AreNotEqual(previousStamp, currentStamp, "Al cambiar permisos, todas las sesiones de los miembros deben quedar revocadas.");
        var updatedClaims = await roleManager.GetClaimsAsync(role);
        CollectionAssert.Contains(updatedClaims.Where(x => x.Type == TenantPermissions.ClaimType).Select(x => x.Value).ToArray(), TenantPermissions.SalesRead);
        CollectionAssert.DoesNotContain(updatedClaims.Where(x => x.Type == TenantPermissions.ClaimType).Select(x => x.Value).ToArray(), TenantPermissions.ReportsRead);
        var roleAudit = await db.TenantAuditEvents.AsNoTracking().SingleAsync(x => x.EntityId == roleId && x.EventCode == "TenantRoleUpdated");
        Assert.AreEqual(userId, roleAudit.ActorUserId);
        Assert.AreEqual(tenantId, roleAudit.TenantId);
        Assert.AreEqual(AuditAction.Updated, roleAudit.Action);
        Assert.IsTrue(JsonSerializer.Deserialize<AuditFieldChangeDto[]>(roleAudit.ChangedValuesJson!)!
            .Single(x => x.Field == "Permisos").After!.Contains(TenantPermissions.SalesRead, StringComparison.Ordinal));

        var nextRoleId = Guid.NewGuid();
        var nextRole = new IdentityRole<Guid> { Id = nextRoleId, Name = TenantRoleIdentity.CustomRoleName(tenantId, nextRoleId) };
        Assert.IsTrue((await roleManager.CreateAsync(nextRole)).Succeeded);
        Assert.IsTrue((await roleManager.AddClaimAsync(nextRole, new Claim(TenantPermissions.RoleDisplayNameClaimType, "Soporte"))).Succeeded);
        Assert.IsTrue((await roleManager.AddClaimAsync(nextRole, new Claim(TenantRoleIdentity.ActiveClaimType, "true"))).Succeeded);
        Assert.IsTrue((await roleManager.AddClaimAsync(nextRole, new Claim(TenantPermissions.ClaimType, TenantPermissions.CrmManage))).Succeeded);
        var userRepository = new EfTenantUserRepository(db, userManager, roleManager, tenantContext, new AllowTenantAccessGuard());
        await userRepository.SetRolesAsync(userId, [nextRoleId]);
        var accessAudit = await db.TenantAuditEvents.AsNoTracking().SingleAsync(x => x.EntityId == userId && x.EventCode == "TenantUserRolesChanged");
        Assert.AreEqual(userId, accessAudit.ActorUserId);
        Assert.AreEqual(userId, accessAudit.SubjectUserId);
        Assert.AreEqual(tenantId, accessAudit.TenantId);
        var roleChange = JsonSerializer.Deserialize<AuditFieldChangeDto[]>(accessAudit.ChangedValuesJson!)!.Single();
        Assert.AreEqual("Ventas", roleChange.Before);
        Assert.AreEqual("Soporte", roleChange.After);
    }

    private sealed class FixedTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new InvalidOperationException("Tenant no disponible.");
        public void SetTenantId(Guid? tenantId) => CurrentTenantId = tenantId;
    }

    private sealed class AllowTenantAccessGuard : ITenantAccessGuard
    {
        public Task EnsureCanOperateAsync(Guid tenantId, Guid? userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
