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

internal static class CustomerReceiptRecorder
{
    public static async Task<Sale> RecordAsync(StoreDbContext db, Guid tenantId, Guid saleId, Guid actorId,
        CustomerReceiptRequest request, IBusinessClock businessClock, CancellationToken cancellationToken)
    {
        if (request.IdempotencyKey == Guid.Empty || actorId == Guid.Empty) throw new DomainException("La clave del recibo y el usuario son obligatorios.");
        await RequireCollectionAccessAsync(db, tenantId, actorId, businessClock, cancellationToken);
        var idempotent = await db.CustomerReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (idempotent is not null)
        {
            if (idempotent.SaleId != saleId || idempotent.Amount != decimal.Round(request.Amount, 2) || idempotent.PaymentMethodId != request.PaymentMethodId || idempotent.Reference != (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim()))
                throw new DomainException("La clave de idempotencia ya pertenece a otro recibo.");
            var existingSale = await db.Sales.AsNoTracking().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).SingleAsync(x => x.Id == saleId, cancellationToken);
            return existingSale;
        }
        var sale = await db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Id = {saleId} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La cuenta por cobrar no existe.");
        var advanceCredits = await db.CustomerAdvanceApplications.AsNoTracking().Where(x => x.SaleId == sale.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        var racedReceipt = await db.CustomerReceipts.FromSqlInterpolated($"SELECT * FROM CustomerReceipts WHERE TenantId = {tenantId} AND IdempotencyKey = {request.IdempotencyKey} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (racedReceipt is not null)
        {
            if (racedReceipt.SaleId != saleId || racedReceipt.Amount != decimal.Round(request.Amount, 2) || racedReceipt.PaymentMethodId != request.PaymentMethodId || racedReceipt.Reference != (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim()))
                throw new DomainException("La clave de idempotencia ya pertenece a otro recibo.");
            return sale;
        }
        if (sale.PaymentMethod != PaymentMethod.Credit || sale.CustomerId is null) throw new DomainException("La venta no tiene saldo a crédito.");
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {registerCode} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El terminal seleccionado no existe o está inactivo.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, actorId, cancellationToken);
        var method = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == request.PaymentMethodId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El medio de pago no existe o está inactivo.");
        var destination = await PaymentDestinationResolver.ResolveAsync(db, tenantId, register.Id, method, cancellationToken);
        CashSession? cashSession = null;
        if (method.Type == PaymentMethodType.Cash)
            cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("Abre el turno de caja para registrar un cobro en efectivo.");
        await RequireCollectionAccessAsync(db, tenantId, actorId, businessClock, cancellationToken);
        var receipt = new CustomerReceipt(tenantId, sale.Id, sale.CustomerId.Value, actorId, request.IdempotencyKey, method.Id, request.Amount,
            method.Name, method.Type, request.Reference, destination.LedgerId, cashSession?.Id, register.NextCashReceiptNumber());
        sale.RecordReceivablePayment(receipt, advanceCredits);
        db.CustomerReceipts.Add(receipt);
        var accounts = await db.ChartAccounts.Where(x => (x.Id == destination.LedgerId || x.Code == "1100") && x.IsActive).ToListAsync(cancellationToken);
        var paymentAccount = accounts.SingleOrDefault(x => x.Id == destination.LedgerId && x.CanReceivePayments);
        var receivableAccount = accounts.SingleOrDefault(x => x.Code == "1100");
        if (paymentAccount is null || receivableAccount is null) throw new DomainException("Revisa las cuentas activas de cobro y cuentas por cobrar.");
        var entry = new JournalEntry(tenantId, $"COB-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40],
            DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), $"Cobro de cliente · {sale.Number}", actorId,
            [new JournalEntryLine(tenantId, paymentAccount.Id, paymentAccount.Code, paymentAccount.Name, receipt.Amount, 0, $"{method.Name} · {sale.CustomerName}"),
             new JournalEntryLine(tenantId, receivableAccount.Id, receivableAccount.Code, receivableAccount.Name, 0, receipt.Amount, $"Abono a {sale.Number}")],
            "CUSTOMERRECEIPT", receipt.Id);
        db.JournalEntries.Add(entry);
        if (cashSession is not null) db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, actorId, CashMovementKind.CashIn, receipt.Amount, $"Cobro a cliente · {sale.Number}", number: receipt.Number));
        return sale;
    }

    private static async Task RequireCollectionAccessAsync(StoreDbContext db, Guid tenantId, Guid actorId, IBusinessClock clock, CancellationToken ct)
    {
        if (db.CurrentUserId != actorId || !await TenantPermissionQueries.UsersWithPermission(db,
                tenantId, TenantPermissions.ReceivablesCollect, clock.UtcNow).AnyAsync(x => x.Id == actorId, ct))
            throw new DomainException("No tienes permiso para registrar abonos.");
    }
}
