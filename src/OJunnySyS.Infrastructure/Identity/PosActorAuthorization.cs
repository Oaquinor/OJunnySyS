using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

internal static class PosActorAuthorization
{
    public static async Task RequireCanUseAsync(StoreDbContext db, ITenantContext tenantContext, Guid tenantId,
        Guid actorUserId, DateTimeOffset now, CancellationToken cancellationToken, string permission = TenantPermissions.PosUse)
    {
        if (actorUserId == Guid.Empty || tenantContext.CurrentUserId != actorUserId ||
            tenantContext.CurrentTenantId != tenantId ||
            !await TenantPermissionQueries.UsersWithPermission(db, tenantId, permission, now)
                .AnyAsync(user => user.Id == actorUserId, cancellationToken))
            throw new TenantAccessException(permission == TenantPermissions.SalesQuotesManage
                ? "Tu usuario no tiene permiso vigente para convertir cotizaciones en esta empresa."
                : "Tu usuario no tiene permiso POS vigente en esta empresa.");
    }
}
