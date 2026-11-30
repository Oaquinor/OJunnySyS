using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Persistence;

internal static class FiscalSequenceAllocator
{
    public static async Task<string> IssueNcfAsync(StoreDbContext db, Guid tenantId, string type, DateOnly issuedOn, CancellationToken cancellationToken)
    {
        if (type is not ("B01" or "B02" or "B03" or "B04" or "B11" or "B12" or "B13" or "B14" or "B15" or "B16" or "B17"))
            throw new DomainException("El tipo de comprobante en papel no está admitido.");
        var sequence = (await db.NcfSequences
            .FromSqlInterpolated($"SELECT * FROM NcfSequences WHERE TenantId = {tenantId} AND Type = {type} AND IsActive = 1 AND NextNumber <= LastNumber AND ValidThrough >= {issuedOn} ORDER BY ValidThrough, FirstNumber LIMIT 1 FOR UPDATE")
            .ToListAsync(cancellationToken)).FirstOrDefault();
        if (sequence is null)
            throw new DomainException($"No hay un rango NCF {type} activo, vigente y disponible. Configura uno autorizado por la DGII antes de emitir este comprobante.");
        return sequence.Issue(issuedOn);
    }
}
