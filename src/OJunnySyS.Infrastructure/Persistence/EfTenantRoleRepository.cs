using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfTenantRoleRepository(
    StoreDbContext db,
    RoleManager<IdentityRole<Guid>> roles,
    UserManager<ApplicationUser> users,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : ITenantRoleRepository
{
    private static readonly string[] BuiltInRoles =
    [AppRoles.Administrator, AppRoles.Manager, AppRoles.Salesperson, AppRoles.Cashier, AppRoles.PurchasingAgent];

    public async Task<IReadOnlyList<TenantRoleDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var builtIns = await roles.Roles.AsNoTracking().Where(x => x.Name != null && BuiltInRoles.Contains(x.Name))
            .OrderBy(x => x.Name).ToListAsync(cancellationToken);
        var prefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        var customRoles = await roles.Roles.AsNoTracking().Where(x => x.Name != null && x.Name.StartsWith(prefix))
            .OrderBy(x => x.Name).ToListAsync(cancellationToken);
        var results = new List<TenantRoleDto>(builtIns.Count + customRoles.Count);
        foreach (var role in builtIns.Concat(customRoles)) results.Add(await ToDtoAsync(role, tenantId, cancellationToken));
        return results.OrderBy(x => x.IsSystem ? 0 : 1).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public async Task<TenantRoleDto> CreateAsync(CreateTenantRoleRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var name = request.Name.Trim();
        if (await NameExistsAsync(tenantId, name, null, cancellationToken)) throw new InvalidOperationException("Ya existe un rol con ese nombre en la empresa.");
        var roleId = Guid.NewGuid();
        var role = new IdentityRole<Guid> { Id = roleId, Name = TenantRoleIdentity.CustomRoleName(tenantId, roleId) };
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var created = await roles.CreateAsync(role);
            if (!created.Succeeded) throw new InvalidOperationException("No se pudo crear el rol. Inténtalo de nuevo.");
            await SetClaimsAsync(role, name, request.Permissions, isActive: true, revision: 1, cancellationToken);
            RecordRoleAudit(tenantId, roleId, AuditAction.Created, "TenantRoleCreated", null, name,
                [], request.Permissions, null, true);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        return await ToDtoAsync(role, tenantId, cancellationToken);
    }

    public async Task<TenantRoleDto> UpdateAsync(Guid id, UpdateTenantRoleRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var role = await FindCustomRoleAsync(id, tenantId, cancellationToken);
        var claims = await roles.GetClaimsAsync(role);
        var revision = TenantRoleIdentity.Revision(claims);
        if (revision != request.ExpectedRevision) throw new InvalidOperationException("El rol cambió en otra sesión. Actualiza la lista antes de guardar.");
        var active = TenantRoleIdentity.IsActive(claims);
        var nextRevision = checked(revision + 1);
        if (await NameExistsAsync(tenantId, request.Name, id, cancellationToken)) throw new InvalidOperationException("Ya existe un rol con ese nombre en la empresa.");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await SetClaimsAsync(role, request.Name.Trim(), request.Permissions, active, nextRevision, cancellationToken);
        await InvalidateRoleMembersAsync(role.Id, cancellationToken);
        var previousName = claims.FirstOrDefault(x => x.Type == TenantPermissions.RoleDisplayNameClaimType)?.Value ?? string.Empty;
        var previousPermissions = claims.Where(x => x.Type == TenantPermissions.ClaimType).Select(x => x.Value!).ToArray();
        RecordRoleAudit(tenantId, role.Id, AuditAction.Updated, "TenantRoleUpdated", previousName, request.Name.Trim(),
            previousPermissions, request.Permissions, active, active);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ToDtoAsync(role, tenantId, cancellationToken);
    }

    public async Task<TenantRoleDto> SetActiveAsync(Guid id, SetTenantRoleActiveRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var role = await FindCustomRoleAsync(id, tenantId, cancellationToken);
        var claims = await roles.GetClaimsAsync(role);
        var revision = TenantRoleIdentity.Revision(claims);
        if (revision != request.ExpectedRevision) throw new InvalidOperationException("El rol cambió en otra sesión. Actualiza la lista antes de guardar.");
        var displayName = claims.FirstOrDefault(x => x.Type == TenantPermissions.RoleDisplayNameClaimType)?.Value ?? "";
        var permissions = claims.Where(x => x.Type == TenantPermissions.ClaimType).Select(x => x.Value!).ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await SetClaimsAsync(role, displayName, permissions, request.IsActive, checked(revision + 1), cancellationToken);
        await InvalidateRoleMembersAsync(role.Id, cancellationToken);
        RecordRoleAudit(tenantId, role.Id, AuditAction.Updated, request.IsActive ? "TenantRoleActivated" : "TenantRoleDeactivated",
            displayName, displayName, permissions, permissions, TenantRoleIdentity.IsActive(claims), request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ToDtoAsync(role, tenantId, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var role = await FindCustomRoleAsync(id, tenantId, cancellationToken);
        if (await db.UserRoles.AnyAsync(x => x.RoleId == role.Id, cancellationToken))
            throw new InvalidOperationException("Este rol está asignado a usuarios. Desactívalo o quítalo de todos los usuarios antes de eliminarlo.");
        var claims = await roles.GetClaimsAsync(role);
        var name = claims.FirstOrDefault(x => x.Type == TenantPermissions.RoleDisplayNameClaimType)?.Value ?? "Rol";
        var permissions = claims.Where(x => x.Type == TenantPermissions.ClaimType).Select(x => x.Value!).ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await roles.DeleteAsync(role);
        if (!result.Succeeded) throw new InvalidOperationException("No se pudo eliminar el rol.");
        RecordRoleAudit(tenantId, role.Id, AuditAction.Deleted, "TenantRoleDeleted", name, null, permissions, [],
            TenantRoleIdentity.IsActive(claims), null);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Guid> AuthorizeAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return tenantId;
    }

    private async Task<IdentityRole<Guid>> FindCustomRoleAsync(Guid id, Guid tenantId, CancellationToken cancellationToken)
    {
        var name = TenantRoleIdentity.CustomRoleName(tenantId, id);
        return await roles.FindByNameAsync(name) ?? throw new KeyNotFoundException("El rol no existe en esta empresa.");
    }

    private async Task<bool> NameExistsAsync(Guid tenantId, string name, Guid? excludingId, CancellationToken cancellationToken)
    {
        var prefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        var candidates = await roles.Roles.AsNoTracking().Where(x => x.Name != null && x.Name.StartsWith(prefix)).ToListAsync(cancellationToken);
        foreach (var role in candidates.Where(x => x.Id != excludingId))
        {
            var claims = await roles.GetClaimsAsync(role);
            if (claims.Any(x => x.Type == TenantPermissions.RoleDisplayNameClaimType &&
                                string.Equals(Normalize(x.Value), Normalize(name), StringComparison.Ordinal))) return true;
        }
        return false;
    }

    private async Task InvalidateRoleMembersAsync(Guid roleId, CancellationToken cancellationToken)
    {
        var members = await db.Users
            .Where(user => db.UserRoles.Any(assignment => assignment.RoleId == roleId && assignment.UserId == user.Id))
            .ToListAsync(cancellationToken);
        foreach (var member in members)
        {
            var result = await users.UpdateSecurityStampAsync(member);
            if (!result.Succeeded)
                throw new InvalidOperationException("No se pudieron invalidar las sesiones de todos los miembros del rol.");
        }
    }

    private void RecordRoleAudit(Guid tenantId, Guid roleId, AuditAction action, string eventCode,
        string? beforeName, string? afterName, IEnumerable<string> beforePermissions, IEnumerable<string> afterPermissions,
        bool? beforeActive, bool? afterActive)
    {
        var values = new List<AuditFieldChangeDto>
        {
            new("Nombre", beforeName, afterName, false),
            new("Permisos", beforeName is null ? null : string.Join(", ", beforePermissions.Order(StringComparer.Ordinal)),
                afterName is null ? null : string.Join(", ", afterPermissions.Order(StringComparer.Ordinal)), false),
            new("Activo", beforeActive?.ToString(), afterActive?.ToString(), false)
        };
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, null, action,
            "Seguridad", "Roles y permisos", "TenantRole", roleId, DateTimeOffset.UtcNow,
            "Succeeded", null, eventCode, null, JsonSerializer.Serialize(new[] { "Name", "Permissions", "Active" }),
            JsonSerializer.Serialize(values)));
    }
    private async Task SetClaimsAsync(IdentityRole<Guid> role, string name, IEnumerable<string> permissions, bool isActive, long revision, CancellationToken cancellationToken)
    {
        var existing = await roles.GetClaimsAsync(role);
        foreach (var claim in existing.Where(x => x.Type is TenantPermissions.RoleDisplayNameClaimType or TenantPermissions.ClaimType or TenantRoleIdentity.ActiveClaimType or TenantRoleIdentity.RevisionClaimType))
        {
            var removed = await roles.RemoveClaimAsync(role, claim);
            if (!removed.Succeeded) throw new InvalidOperationException("No se pudieron actualizar los permisos del rol.");
        }
        var nextClaims = new List<Claim>
        {
            new(TenantPermissions.RoleDisplayNameClaimType, name),
            new(TenantRoleIdentity.ActiveClaimType, isActive ? "true" : "false"),
            new(TenantRoleIdentity.RevisionClaimType, revision.ToString(CultureInfo.InvariantCulture))
        };
        nextClaims.AddRange(permissions.Distinct(StringComparer.Ordinal).Select(x => new Claim(TenantPermissions.ClaimType, x)));
        foreach (var claim in nextClaims)
        {
            var added = await roles.AddClaimAsync(role, claim);
            if (!added.Succeeded) throw new InvalidOperationException("No se pudieron guardar los permisos del rol.");
        }
    }

    private async Task<TenantRoleDto> ToDtoAsync(IdentityRole<Guid> role, Guid tenantId, CancellationToken cancellationToken)
    {
        var claims = await roles.GetClaimsAsync(role);
        var displayName = claims.FirstOrDefault(x => x.Type == TenantPermissions.RoleDisplayNameClaimType)?.Value
            ?? TenantRoleIdentity.BuiltInRoleLabel(role.Name ?? "Rol");
        var permissions = claims.Where(x => x.Type == TenantPermissions.ClaimType).Select(x => x.Value!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var isSystem = !TenantRoleIdentity.IsCustomRole(role.Name, tenantId);
        var memberCount = await db.UserRoles.CountAsync(x => x.RoleId == role.Id, cancellationToken);
        return new(role.Id, displayName, permissions, memberCount, isSystem, isSystem || TenantRoleIdentity.IsActive(claims), TenantRoleIdentity.Revision(claims));
    }

    private static string Normalize(string? value) => (value ?? "").Trim().Normalize(System.Text.NormalizationForm.FormKC).ToUpperInvariant();
}
