using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

public static class TenantPermissionQueries
{
    public static string AuditOverrideType(Guid tenantId) => $"ojunnysy:{tenantId:N}:audit.read";

    public static IndividualAccess ResolveAuditOverride(IEnumerable<string?> values)
    {
        var set = values.ToHashSet(StringComparer.Ordinal);
        return set.Contains(nameof(IndividualAccess.Deny)) ? IndividualAccess.Deny
            : set.Contains(nameof(IndividualAccess.Grant)) ? IndividualAccess.Grant : IndividualAccess.Inherit;
    }

    public static IQueryable<ApplicationUser> UsersWithPermission(StoreDbContext db, Guid tenantId, string permission, DateTimeOffset now)
    {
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
                 db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && claim.ClaimValue == permission)
             select membership.UserId).Any());
        if (permission != TenantPermissions.AuditRead) return byRole;
        var type = AuditOverrideType(tenantId);
        return active.Where(user =>
            !db.UserClaims.Any(c => c.UserId == user.Id && c.ClaimType == type && c.ClaimValue == nameof(IndividualAccess.Deny)) &&
            (db.UserClaims.Any(c => c.UserId == user.Id && c.ClaimType == type && c.ClaimValue == nameof(IndividualAccess.Grant))
                || byRole.Any(member => member.Id == user.Id)));
    }
}
