using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

internal static class PosDiscountAuthorization
{
    public static async Task RequireCanApplyAsync(StoreDbContext db, Guid tenantId, Guid actorUserId, CancellationToken cancellationToken)
    {
        var prefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        var allowed = await (from membership in db.UserRoles
            join role in db.Roles on membership.RoleId equals role.Id
            where membership.UserId == actorUserId && role.Name != null &&
                (role.Name == AppRoles.Administrator || role.Name == AppRoles.Manager ||
                 (role.Name.StartsWith(prefix) &&
                  db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && claim.ClaimValue == TenantPermissions.DiscountsApply) &&
                  !db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantRoleIdentity.ActiveClaimType && claim.ClaimValue == "false")))
            select role.Id).AnyAsync(cancellationToken);
        if (!allowed) throw new DomainException("Tu usuario no tiene permiso para aplicar descuentos.");
    }
}
