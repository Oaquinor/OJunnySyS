using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Web.Identity;

public sealed class CurrentReadAccess(string permission, bool statement = false) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
    public bool Statement { get; } = statement;
}

public sealed class ReadAccessHandler(IDbContextFactory<StoreDbContext> factory)
    : AuthorizationHandler<CurrentReadAccess>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CurrentReadAccess requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(context.User.FindFirstValue("tenant_id"), out var tenant) ||
            !Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return;

        await using var db = await factory.CreateDbContextAsync();
        db.CurrentTenantId = tenant;
        db.CurrentUserId = actor;
        if (await TenantPermissionQueries.UsersWithPermission(db, tenant, requirement.Permission, DateTimeOffset.UtcNow, requirement.Statement)
            .AnyAsync(u => u.Id == actor))
            context.Succeed(requirement);
    }
}
