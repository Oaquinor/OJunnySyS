using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Web.Identity;

public sealed class CurrentAuditAccess : IAuthorizationRequirement { }

public sealed class AuditAccessHandler(IDbContextFactory<StoreDbContext> factory)
    : AuthorizationHandler<CurrentAuditAccess>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CurrentAuditAccess requirement)
    {
        if (!context.User.HasClaim(TenantPermissions.ClaimType, TenantPermissions.AuditRead) ||
            !Guid.TryParse(context.User.FindFirstValue("tenant_id"), out var tenant) ||
            !Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return;

        await using var db = await factory.CreateDbContextAsync();
        db.CurrentTenantId = tenant;
        db.CurrentUserId = actor;
        if (await TenantPermissionQueries.UsersWithPermission(db, tenant, TenantPermissions.AuditRead, DateTimeOffset.UtcNow)
            .AnyAsync(u => u.Id == actor))
            context.Succeed(requirement);
    }
}
