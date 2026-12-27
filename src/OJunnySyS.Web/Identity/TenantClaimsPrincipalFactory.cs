using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Web.Identity;

public sealed class TenantClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.TenantId is not { } tenantId) return identity;
        identity.AddClaim(new Claim("tenant_id", tenantId.ToString("D")));

        foreach (var claim in identity.FindAll(TenantPermissions.ClaimType).ToArray()) identity.RemoveClaim(claim);
        foreach (var roleName in await UserManager.GetRolesAsync(user))
        {
            var role = await RoleManager.FindByNameAsync(roleName);
            if (role is null) continue;
            var roleClaims = await RoleManager.GetClaimsAsync(role);
            if (TenantRoleIdentity.IsCustomRole(role.Name, tenantId) && !TenantRoleIdentity.IsActive(roleClaims)) continue;
            if (TenantRoleIdentity.IsCustomRole(role.Name, tenantId) || AppRoles.All.Contains(roleName))
                foreach (var permission in roleClaims.Where(x => x.Type == TenantPermissions.ClaimType && TenantPermissions.IsValid(x.Value)))
                    identity.AddClaim(new Claim(TenantPermissions.ClaimType, permission.Value));
        }
        var type = TenantPermissionQueries.OverrideType(tenantId, TenantPermissions.AuditRead);
        var access = TenantPermissionQueries.ResolveOverride(identity.FindAll(type).Select(c => c.Value));
        if (access == IndividualAccess.Deny)
        {
            foreach (var claim in identity.FindAll(TenantPermissions.ClaimType).Where(c => c.Value == TenantPermissions.AuditRead).ToArray())
                identity.RemoveClaim(claim);
        }
        if (access == IndividualAccess.Grant && !identity.HasClaim(TenantPermissions.ClaimType, TenantPermissions.AuditRead))
            identity.AddClaim(new Claim(TenantPermissions.ClaimType, TenantPermissions.AuditRead));
        return identity;
    }
}
