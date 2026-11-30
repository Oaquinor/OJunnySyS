using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.Identity;

internal static class PosRegisterAccess
{
    public static async Task EnsureUserCanUseAsync(StoreDbContext db, Guid tenantId, Guid registerId, Guid userId, CancellationToken cancellationToken)
    {
        var hasRestrictions = await db.PosRegisterUsers.AnyAsync(x => x.RegisterId == registerId, cancellationToken);
        if (!hasRestrictions) return;
        if (!await db.PosRegisterUsers.AnyAsync(x => x.RegisterId == registerId && x.UserId == userId && x.TenantId == tenantId, cancellationToken))
            throw new DomainException("Tu usuario no está habilitado para operar en este terminal POS.");
    }
}
