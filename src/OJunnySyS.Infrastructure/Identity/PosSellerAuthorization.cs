using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

internal static class PosSellerAuthorization
{
    public static async Task<string?> RequireActiveSellerNameAsync(StoreDbContext db, Guid tenantId, Guid? sellerUserId, CancellationToken cancellationToken)
    {
        if (sellerUserId is null) return null;
        var userId = sellerUserId.Value;
        var seller = await db.Users.FromSqlInterpolated($"SELECT * FROM AspNetUsers WHERE Id = {userId} AND TenantId = {tenantId} AND EmailConfirmed = 1 AND (LockoutEnd IS NULL OR LockoutEnd <= UTC_TIMESTAMP()) FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El vendedor seleccionado no está activo y confirmado en esta empresa.");
        var customRolePrefix = TenantRoleIdentity.CustomRolePrefix(tenantId);
        var sellerPermissions = new[] { TenantPermissions.SalesQuotesManage, TenantPermissions.PosUse };
        var hasSellerRole = await (from userRole in db.UserRoles
                                   join role in db.Roles on userRole.RoleId equals role.Id
                                   where userRole.UserId == seller.Id && role.Name != null
                                         && (role.Name == AppRoles.Administrator || role.Name == AppRoles.Manager || role.Name == AppRoles.Salesperson || role.Name.StartsWith(customRolePrefix))
                                         && db.RoleClaims.Any(claim => claim.RoleId == role.Id && claim.ClaimType == TenantPermissions.ClaimType && sellerPermissions.Contains(claim.ClaimValue!))
                                         && (!role.Name.StartsWith(customRolePrefix) || !db.RoleClaims.Any(claim => claim.RoleId == role.Id
                                             && claim.ClaimType == TenantRoleIdentity.ActiveClaimType && claim.ClaimValue == "false"))
                                   select role.Id).AnyAsync(cancellationToken);
        if (!hasSellerRole) throw new DomainException("La cuenta seleccionada no puede asignarse como vendedor.");
        return seller.DisplayName;
    }
}
