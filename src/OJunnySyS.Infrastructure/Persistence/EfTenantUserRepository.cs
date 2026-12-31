using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfTenantUserRepository(
    StoreDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roles,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : ITenantUserRepository
{
    public async Task<IReadOnlyList<TenantUserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var tenantUsers = await db.Users.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.DisplayName).ToListAsync(cancellationToken);
        var result = new List<TenantUserDto>(tenantUsers.Count);
        foreach (var user in tenantUsers) result.Add(await ToDtoAsync(user, tenantId));
        return result;
    }

    public async Task<IReadOnlyList<TenantMemberDto>> GetActiveMembersAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        return await TenantMemberQueries.ActiveMembers(db, tenantId, DateTimeOffset.UtcNow).AsNoTracking()
            .OrderBy(user => user.DisplayName).ThenBy(user => user.Id)
            .Select(user => new TenantMemberDto(user.Id, user.DisplayName)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TenantMemberDto>> GetActiveSalespeopleAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var customRolePrefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        var sellerPermissions = new[] { TenantPermissions.SalesQuotesManage, TenantPermissions.PosUse };
        return await (from user in db.Users.AsNoTracking()
                      join userRole in db.UserRoles on user.Id equals userRole.UserId
                      join role in db.Roles on userRole.RoleId equals role.Id
                      where user.TenantId == tenantId && user.EmailConfirmed && (user.LockoutEnd == null || user.LockoutEnd <= now) &&
                            role.Name != null &&
                            (role.Name == AppRoles.Administrator || role.Name == AppRoles.Manager || role.Name == AppRoles.Salesperson || role.Name.StartsWith(customRolePrefix)) &&
                            db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && sellerPermissions.Contains(claim.ClaimValue!)) &&
                            (!role.Name.StartsWith(customRolePrefix) || !db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantRoleIdentity.ActiveClaimType && claim.ClaimValue == "false"))
                      orderby user.DisplayName
                      select new TenantMemberDto(user.Id, user.DisplayName)).Distinct().ToListAsync(cancellationToken);
    }

    public async Task<TenantInvitationTokenDto> CreateInvitationAsync(CreateTenantUserRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("La empresa activa no existe.");
        await TenantPlanLimitQueries.EnsureUserCapacityAsync(db, tenantId, cancellationToken);
        if (await users.FindByEmailAsync(request.Email) is not null)
            throw new InvalidOperationException("Ya existe una cuenta con ese correo electrónico.");
        var assignedRoles = await ResolveAssignableRolesAsync(request.RoleIds, tenantId, cancellationToken);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = request.Email, Email = request.Email,
            DisplayName = request.DisplayName, TenantId = tenantId,
            EmailConfirmed = false, MustChangePassword = true, LockoutEnabled = true
        };
        var create = await users.CreateAsync(user);
        if (!create.Succeeded) throw new InvalidOperationException(string.Join(" ", create.Errors.Select(x => x.Description)));
        foreach (var role in assignedRoles)
        {
            var assign = await users.AddToRoleAsync(user, role.Name!);
            if (assign.Succeeded) continue;
            await users.DeleteAsync(user);
            throw new InvalidOperationException("No se pudieron asignar todos los roles seleccionados.");
        }
        var assignedRoleLabels = await GetRoleLabelsAsync(assignedRoles.Select(x => x.Name!), cancellationToken);
        RecordUserAccessAudit(tenantId, user.Id, AuditAction.Created, "TenantUserInvited", "Roles", null,
            string.Join(", ", assignedRoleLabels));
        await db.SaveChangesAsync(cancellationToken);
        var token = await users.GeneratePasswordResetTokenAsync(user);
        await transaction.CommitAsync(cancellationToken);
        return new TenantInvitationTokenDto(await ToDtoAsync(user, tenantId), token);
    }

    public async Task<TenantInvitationTokenDto> GetInvitationTokenAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.TenantId == tenantId, cancellationToken)
            ?? throw new KeyNotFoundException("La cuenta no existe en esta empresa.");
        if (user.EmailConfirmed) throw new InvalidOperationException("Esta cuenta ya confirmó su correo.");
        var token = await users.GeneratePasswordResetTokenAsync(user);
        return new TenantInvitationTokenDto(await ToDtoAsync(user, tenantId), token);
    }

    public async Task SetReadAccessAsync(Guid userId, string permission, IndividualAccess expected, IndividualAccess access, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(access) || !Enum.IsDefined(expected)) throw new ArgumentException("Permiso no válido.");
        var tenantId = await AuthorizeAsync(ct);
        if (tenantContext.CurrentUserId is not Guid actor || actor == userId)
            throw new InvalidOperationException("Selecciona otra cuenta.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var target = await db.Users.FromSqlInterpolated($"SELECT * FROM AspNetUsers WHERE TenantId = {tenantId} AND Id = {userId} FOR UPDATE")
            .AsNoTracking().SingleOrDefaultAsync(ct);
        if (target == null || !target.EmailConfirmed || target.LockoutEnd > DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Selecciona una cuenta activa de la empresa.");
        var membership = from link in db.UserRoles join role in db.Roles on link.RoleId equals role.Id
                         select new { link.UserId, role.Name };
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.TenantId == tenantId && u.EmailConfirmed &&
            (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow) &&
            membership.Any(m => m.UserId == u.Id && m.Name == AppRoles.Administrator), ct) ||
            await membership.AnyAsync(m => m.UserId == userId &&
                (m.Name == AppRoles.Administrator || m.Name == AppRoles.PlatformAdministrator), ct))
            throw new InvalidOperationException("No se permite modificar esta cuenta.");
        var type = TenantPermissionQueries.OverrideType(tenantId, permission);
        var claims = await db.UserClaims.Where(c => c.UserId == userId && c.ClaimType == type).ToListAsync(ct);
        var current = TenantPermissionQueries.ResolveOverride(claims.Select(c => c.ClaimValue));
        if (current != expected) throw new InvalidOperationException("El permiso cambió. Actualiza la página.");
        if (access == current) return;

        db.UserClaims.RemoveRange(claims);
        if (access != IndividualAccess.Inherit)
            db.UserClaims.Add(new IdentityUserClaim<Guid> { UserId = userId, ClaimType = type, ClaimValue = access.ToString() });
        var user = await FindTenantUserAsync(userId, tenantId, ct);
        RecordUserAccessAudit(tenantId, userId, AuditAction.SecurityEvent, permission == TenantPermissions.AuditRead ? "TenantAuditAccessChanged" : "TenantReceivablesAccessChanged",
            permission, current.ToString(), access.ToString());
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded) throw new InvalidOperationException("Actualiza la cuenta antes de guardar.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RevokeSessionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        if (tenantContext.CurrentUserId is not Guid actor || actor == userId)
            throw new InvalidOperationException("Selecciona otra cuenta de la empresa.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var admin = await (from member in db.Users.AsNoTracking()
                           join link in db.UserRoles on member.Id equals link.UserId
                           join role in db.Roles on link.RoleId equals role.Id
                           where member.Id == actor && member.TenantId == tenantId && role.Name == AppRoles.Administrator
                           select member.Id).AnyAsync(cancellationToken);
        if (!admin) throw new InvalidOperationException("Se requiere un administrador de la empresa.");
        var user = await FindTenantUserAsync(userId, tenantId, cancellationToken);
        if (!user.EmailConfirmed || await users.IsInRoleAsync(user, AppRoles.PlatformAdministrator))
            throw new InvalidOperationException("Esta cuenta no admite el cierre de sesiones desde la empresa.");

        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded) throw new InvalidOperationException("No se pudieron cerrar las sesiones. Actualiza la página.");
        RecordUserAccessAudit(tenantId, userId, AuditAction.SecurityEvent, "TenantUserSessionsRevoked",
            "Sesiones", null, "Revocadas");
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<TenantUserDto> SetActiveAsync(Guid userId, Guid actorId, bool isActive, CancellationToken cancellationToken = default)
    {
        if (!isActive && userId == actorId) throw new InvalidOperationException("No puedes desactivar tu propia cuenta.");
        var tenantId = await AuthorizeAsync(cancellationToken);
        var user = await FindTenantUserAsync(userId, tenantId, cancellationToken);
        var assigned = await users.GetRolesAsync(user);
        if (!isActive && assigned.Contains(AppRoles.Administrator, StringComparer.Ordinal))
        {
            var administratorRole = await roles.FindByNameAsync(AppRoles.Administrator)
                ?? throw new InvalidOperationException("El rol de administrador no está configurado.");
            var activeAdmins = await (from userRole in db.UserRoles
                                      join candidate in db.Users on userRole.UserId equals candidate.Id
                                      where userRole.RoleId == administratorRole.Id && candidate.TenantId == tenantId
                                      select candidate).CountAsync(x => x.LockoutEnd == null || x.LockoutEnd <= DateTimeOffset.UtcNow, cancellationToken);
            if (activeAdmins <= 1) throw new InvalidOperationException("La empresa debe conservar al menos un administrador activo.");
        }
        var wasActive = user.LockoutEnd is null || user.LockoutEnd <= DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        user.LockoutEnabled = true;
        // MySQL DATETIME(6) can round .NET MaxValue into year 10000.
        // Keep an indefinite administrative lock at a whole UTC second, safely below that boundary.
        user.LockoutEnd = isActive ? null : new DateTimeOffset(9999, 12, 30, 0, 0, 0, TimeSpan.Zero);
        var update = await users.UpdateAsync(user);
        if (!update.Succeeded) throw new InvalidOperationException(string.Join(" ", update.Errors.Select(x => x.Description)));
        var stampUpdate = await users.UpdateSecurityStampAsync(user);
        if (!stampUpdate.Succeeded) throw new InvalidOperationException("No se pudo invalidar la sesión de esta cuenta.");
        RecordUserAccessAudit(tenantId, userId, AuditAction.Updated, isActive ? "TenantUserActivated" : "TenantUserDeactivated",
            "IsActive", wasActive.ToString(), isActive.ToString());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ToDtoAsync(user, tenantId);
    }

    public async Task<TenantUserDto> SetRolesAsync(Guid userId, IReadOnlyList<Guid> roleIds, CancellationToken cancellationToken = default)
    {
        var tenantId = await AuthorizeAsync(cancellationToken);
        var user = await FindTenantUserAsync(userId, tenantId, cancellationToken);
        var nextRoles = await ResolveAssignableRolesAsync(roleIds, tenantId, cancellationToken);
        var currentRoles = await users.GetRolesAsync(user);
        var hasAdmin = currentRoles.Contains(AppRoles.Administrator, StringComparer.Ordinal);
        var keepsAdmin = nextRoles.Any(x => x.Name == AppRoles.Administrator);
        if (hasAdmin && !keepsAdmin)
        {
            var admin = await roles.FindByNameAsync(AppRoles.Administrator)
                ?? throw new InvalidOperationException("El rol de administrador no está configurado.");
            var otherActiveAdmins = await (from userRole in db.UserRoles
                                           join candidate in db.Users on userRole.UserId equals candidate.Id
                                           where userRole.RoleId == admin.Id && candidate.Id != userId && candidate.TenantId == tenantId
                                           select candidate).CountAsync(x => x.LockoutEnd == null || x.LockoutEnd <= DateTimeOffset.UtcNow, cancellationToken);
            if (otherActiveAdmins == 0) throw new InvalidOperationException("La empresa debe conservar al menos un administrador activo.");
        }

        var nextNames = nextRoles.Select(x => x.Name!).ToHashSet(StringComparer.Ordinal);
        var previousRoleLabels = await GetRoleLabelsAsync(currentRoles.Where(x => x != AppRoles.PlatformAdministrator), cancellationToken);
        var nextRoleLabels = await GetRoleLabelsAsync(nextNames.Where(x => x != AppRoles.PlatformAdministrator), cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var roleName in currentRoles.Where(x => !nextNames.Contains(x) && x != AppRoles.PlatformAdministrator))
        {
            var result = await users.RemoveFromRoleAsync(user, roleName);
            if (!result.Succeeded) throw new InvalidOperationException("No se pudieron reemplazar los roles del usuario.");
        }
        foreach (var roleName in nextNames.Where(x => !currentRoles.Contains(x, StringComparer.Ordinal)))
        {
            var result = await users.AddToRoleAsync(user, roleName);
            if (!result.Succeeded) throw new InvalidOperationException("No se pudieron asignar todos los roles seleccionados.");
        }
        var stampUpdate = await users.UpdateSecurityStampAsync(user);
        if (!stampUpdate.Succeeded) throw new InvalidOperationException("No se pudo invalidar la sesión de esta cuenta.");
        RecordUserAccessAudit(tenantId, userId, AuditAction.Updated, "TenantUserRolesChanged", "Roles",
            string.Join(", ", previousRoleLabels), string.Join(", ", nextRoleLabels));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await ToDtoAsync(user, tenantId);
    }

    private async Task<string[]> GetRoleLabelsAsync(IEnumerable<string> roleNames, CancellationToken cancellationToken)
    {
        var labels = new List<string>();
        foreach (var roleName in roleNames.Order(StringComparer.Ordinal))
        {
            var role = await roles.FindByNameAsync(roleName);
            if (role is null) continue;
            var claims = await roles.GetClaimsAsync(role);
            labels.Add(claims.FirstOrDefault(x => x.Type == TenantPermissions.RoleDisplayNameClaimType)?.Value
                ?? TenantRoleIdentity.BuiltInRoleLabel(roleName));
        }
        return labels.ToArray();
    }

    private void RecordUserAccessAudit(Guid tenantId, Guid userId, AuditAction action, string eventCode,
        string field, string? before, string? after)
    {
        db.TenantAuditEvents.Add(new TenantAuditEvent(tenantId, tenantContext.CurrentUserId, userId, action,
            "Seguridad", "Usuarios y accesos", "TenantUser", userId, DateTimeOffset.UtcNow,
            "Succeeded", null, eventCode, null, JsonSerializer.Serialize(new[] { field }),
            JsonSerializer.Serialize(new[] { new AuditFieldChangeDto(field, before, after, false) })));
    }

    private async Task<Guid> AuthorizeAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return tenantId;
    }

    private async Task<List<IdentityRole<Guid>>> ResolveAssignableRolesAsync(IReadOnlyList<Guid> roleIds, Guid tenantId, CancellationToken cancellationToken)
    {
        var ids = roleIds.Where(x => x != Guid.Empty).Distinct().ToArray();
        if (ids.Length is < 1 or > 8) throw new ArgumentException("Selecciona entre 1 y 8 roles.");
        var candidates = await roles.Roles.Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        if (candidates.Count != ids.Length) throw new ArgumentException("Uno o más roles ya no existen.");
        foreach (var role in candidates)
        {
            var allowed = TenantRoleIdentity.IsBuiltInRole(role.Name) || TenantRoleIdentity.IsCustomRole(role.Name, tenantId);
            if (!allowed) throw new ArgumentException("No puedes asignar roles de plataforma ni roles de otra empresa.");
            var claims = await roles.GetClaimsAsync(role);
            if (TenantRoleIdentity.IsCustomRole(role.Name, tenantId) && !TenantRoleIdentity.IsActive(claims))
                throw new ArgumentException("No se pueden asignar roles desactivados.");
        }
        return candidates;
    }

    private async Task<ApplicationUser> FindTenantUserAsync(Guid id, Guid tenantId, CancellationToken cancellationToken) =>
        await db.Users.SingleOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, cancellationToken)
        ?? throw new KeyNotFoundException("La cuenta no existe en esta empresa.");

    private async Task<TenantUserDto> ToDtoAsync(ApplicationUser user, Guid tenantId)
    {
        var assignedNames = await users.GetRolesAsync(user);
        var result = new List<string>();
        foreach (var roleName in assignedNames.Where(x => x != AppRoles.PlatformAdministrator))
        {
            var role = await roles.FindByNameAsync(roleName);
            if (role is null || !(TenantRoleIdentity.IsBuiltInRole(roleName) || TenantRoleIdentity.IsCustomRole(roleName, tenantId))) continue;
            var claims = await roles.GetClaimsAsync(role);
            if (TenantRoleIdentity.IsCustomRole(roleName, tenantId) && !TenantRoleIdentity.IsActive(claims)) continue;
            result.Add(claims.FirstOrDefault(x => x.Type == TenantPermissions.RoleDisplayNameClaimType)?.Value ?? TenantRoleIdentity.BuiltInRoleLabel(roleName));
        }
        IndividualAccess? audit = null, receivables = null;
        if (!assignedNames.Contains(AppRoles.Administrator) && !assignedNames.Contains(AppRoles.PlatformAdministrator))
        {
            var overrides = await users.GetClaimsAsync(user);
            IndividualAccess Resolve(string permission) => TenantPermissionQueries.ResolveOverride(
                overrides.Where(c => c.Type == TenantPermissionQueries.OverrideType(tenantId, permission)).Select(c => c.Value));
            audit = Resolve(TenantPermissions.AuditRead);
            receivables = Resolve(TenantPermissions.ReceivablesView);
        }
        return new(user.Id, user.DisplayName, user.Email ?? string.Empty, result.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
            user.EmailConfirmed && (user.LockoutEnd is null || user.LockoutEnd <= DateTimeOffset.UtcNow),
            user.MustChangePassword, user.EmailConfirmed, user.LockoutEnd) { AuditOverride = audit, ReceivablesOverride = receivables };
    }
}
