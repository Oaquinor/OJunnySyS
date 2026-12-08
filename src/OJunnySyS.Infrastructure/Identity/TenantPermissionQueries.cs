using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

internal static class TenantPermissionQueries
{
    public static IQueryable<ApplicationUser> UsersWithPermission(StoreDbContext db, Guid tenantId, string permission, DateTimeOffset now)
    {
        var prefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        return db.Users.Where(user => user.TenantId == tenantId && user.EmailConfirmed &&
            (user.LockoutEnd == null || user.LockoutEnd <= now) &&
            (from membership in db.UserRoles
             join role in db.Roles on membership.RoleId equals role.Id
             where membership.UserId == user.Id && role.Name != null &&
                 (AppRoles.All.Contains(role.Name) || role.Name.StartsWith(prefix)) &&
                 (!role.Name.StartsWith(prefix) || !db.RoleClaims.Any(claim => claim.RoleId == role.Id &&
                     claim.ClaimType == TenantRoleIdentity.ActiveClaimType && claim.ClaimValue == "false")) &&
                 db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && claim.ClaimValue == permission)
             select membership.UserId).Any());
    }
}
