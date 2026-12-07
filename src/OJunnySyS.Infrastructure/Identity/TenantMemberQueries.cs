using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

internal static class TenantMemberQueries
{
    public static IQueryable<ApplicationUser> ActiveMembers(StoreDbContext db, Guid tenantId, DateTimeOffset now)
    {
        var prefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        var builtInRoles = new[] { AppRoles.Administrator, AppRoles.Manager, AppRoles.Salesperson, AppRoles.PurchasingAgent, AppRoles.Cashier };
        var permissions = TenantPermissions.All.Select(x => x.Code).ToArray();
        return db.Users.Where(user => user.TenantId == tenantId && user.EmailConfirmed &&
            (user.LockoutEnd == null || user.LockoutEnd <= now) &&
            (from membership in db.UserRoles
             join role in db.Roles on membership.RoleId equals role.Id
             where membership.UserId == user.Id && role.Name != null &&
                 (builtInRoles.Contains(role.Name) ||
                  role.Name.StartsWith(prefix) &&
                  !db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantRoleIdentity.ActiveClaimType && claim.ClaimValue == "false") &&
                  db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && permissions.Contains(claim.ClaimValue!)))
             select membership.UserId).Any());
    }
}
