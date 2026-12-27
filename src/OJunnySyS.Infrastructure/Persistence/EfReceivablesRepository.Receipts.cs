using Microsoft.EntityFrameworkCore;
using System.Data;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfReceivablesRepository
{
    public async Task<Sale> RecordCustomerReceiptAsync(Guid saleId, Guid actorId, CustomerReceiptRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await OJunnySyS.Infrastructure.Identity.TenantPermissionQueries.UsersWithPermission(
            db, tenantContext.GetRequiredTenantId(), TenantPermissions.ReceivablesManage,
            businessClock.UtcNow).AnyAsync(x => x.Id == actorId, cancellationToken))
            throw new DomainException("No tienes permiso para registrar abonos.");
        var sale = await CustomerReceiptRecorder.RecordAsync(db, tenantContext.GetRequiredTenantId(), saleId,
            actorId, request, businessClock, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return sale;
    }
}
