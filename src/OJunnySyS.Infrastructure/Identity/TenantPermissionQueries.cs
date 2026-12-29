using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

public static class TenantPermissionQueries
{
    public static string OverrideType(Guid tenantId, string permission)
    {
        if (permission is not (TenantPermissions.AuditRead or TenantPermissions.ReceivablesView))
            throw new ArgumentException("Este permiso no admite excepciones individuales.", nameof(permission));
        return $"ojunnysy:{tenantId:N}:{permission}";
    }

    public static IndividualAccess ResolveOverride(IEnumerable<string?> values)
    {
        var set = values.ToHashSet(StringComparer.Ordinal);
        return set.Contains(nameof(IndividualAccess.Deny)) ? IndividualAccess.Deny
            : set.Contains(nameof(IndividualAccess.Grant)) ? IndividualAccess.Grant : IndividualAccess.Inherit;
    }

    public static IQueryable<ApplicationUser> UsersWithPermission(StoreDbContext db, Guid tenantId, string permission, DateTimeOffset now, bool statement = false)
    {
        string[] accepted = permission switch
        {
            TenantPermissions.ReceivablesView => [TenantPermissions.ReceivablesManage, statement ? TenantPermissions.CustomersManage : TenantPermissions.ReceivablesView],
            TenantPermissions.ReceivablesCollect or TenantPermissions.ReceivablesHistory => [permission, TenantPermissions.ReceivablesManage],
            _ => [permission]
        };
        var prefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        var active = db.Users.Where(user => user.TenantId == tenantId && user.EmailConfirmed &&
            (user.LockoutEnd == null || user.LockoutEnd <= now));
        var byRole = db.Users.Where(user => user.TenantId == tenantId && user.EmailConfirmed &&
            (user.LockoutEnd == null || user.LockoutEnd <= now) &&
            (from membership in db.UserRoles
             join role in db.Roles on membership.RoleId equals role.Id
             where membership.UserId == user.Id && role.Name != null &&
                 (AppRoles.All.Contains(role.Name) || role.Name.StartsWith(prefix)) &&
                 (!role.Name.StartsWith(prefix) || !db.RoleClaims.Any(claim => claim.RoleId == role.Id &&
                     claim.ClaimType == TenantRoleIdentity.ActiveClaimType && claim.ClaimValue == "false")) &&
                 db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && accepted.Contains(claim.ClaimValue!))
             select membership.UserId).Any());
        if (permission is not (TenantPermissions.AuditRead or TenantPermissions.ReceivablesView)) return byRole;
        var type = OverrideType(tenantId, permission);
        return active.Where(user =>
            !db.UserClaims.Any(c => c.UserId == user.Id && c.ClaimType == type && c.ClaimValue == nameof(IndividualAccess.Deny)) &&
            (db.UserClaims.Any(c => c.UserId == user.Id && c.ClaimType == type && c.ClaimValue == nameof(IndividualAccess.Grant))
                || byRole.Any(member => member.Id == user.Id)));
    }
}
