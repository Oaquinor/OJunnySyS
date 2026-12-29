using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfReceivablesRepository
{
    private async Task RequireCollectionAsync(StoreDbContext db, Guid actor, string permission, CancellationToken ct)
    {
        if (actor != tenantContext.CurrentUserId || !await TenantPermissionQueries.UsersWithPermission(db,
                tenantContext.GetRequiredTenantId(), permission, businessClock.UtcNow).AnyAsync(u => u.Id == actor, ct))
            throw new DomainException("No tienes permiso para esta operación de cartera.");
    }

    public async Task<IReadOnlyList<ReceiptHistoryItem>> HistoryAsync(Guid actor, CancellationToken ct)
    {
        await using var db = await CreateDbContextAsync(ct);
        await RequireCollectionAsync(db, actor, TenantPermissions.ReceivablesHistory, ct);
        return await (from r in db.CustomerReceipts.AsNoTracking()
            join s in db.Sales on r.SaleId equals s.Id
            join e in db.JournalEntries.Where(x => x.SourceType == "CUSTOMERRECEIPT") on (Guid?)r.Id equals e.SourceId into entries
            from entry in entries.DefaultIfEmpty()
            orderby r.CreatedAtUtc descending, r.Number descending
            select new ReceiptHistoryItem(r.Id, r.Number, s.Id, s.Number, s.CustomerName, r.Amount, r.MethodName,
                r.Reference, r.CreatedAtUtc, entry == null ? null : entry.Id, entry == null ? null : entry.Number,
                r.ReversesReceiptId, db.CustomerReceipts.Where(x => x.Id == r.ReversesReceiptId).Select(x => x.Number).FirstOrDefault(),
                r.Amount > 0 && r.MethodType == PaymentMethodType.Cash && entry != null &&
                db.CashSessions.Any(x => x.Id == r.CashSessionId && x.Status == CashSessionStatus.Open) &&
                !db.CustomerReceipts.Any(x => x.ReversesReceiptId == r.Id))).Take(50).ToListAsync(ct);
    }

    public async Task<string> ReverseCashAsync(Guid receiptId, Guid actor, string reason, CancellationToken ct)
    {
        await using var db = await CreateDbContextAsync(ct);
        var tenant = tenantContext.GetRequiredTenantId();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await RequireCollectionAsync(db, actor, TenantPermissions.ReceivablesHistory, ct);
        await RequireCollectionAsync(db, actor, TenantPermissions.ReceiptReverse, ct);
        var original = await db.CustomerReceipts.FromSqlInterpolated(
            $"SELECT * FROM CustomerReceipts WHERE TenantId={tenant} AND Id={receiptId} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException("No se encontró el recibo.");
        var previous = await db.CustomerReceipts.SingleOrDefaultAsync(x => x.ReversesReceiptId == receiptId, ct);
        if (previous != null) throw new DomainException($"Ya existe la reversión {previous.Number}.");
        var sale = await db.Sales.FromSqlInterpolated(
            $"SELECT * FROM Sales WHERE TenantId={tenant} AND Id={original.SaleId} FOR UPDATE").SingleAsync(ct);
        if (sale.Status != SaleStatus.Completed || sale.PaymentMethod != PaymentMethod.Credit ||
            await db.SaleReturns.AnyAsync(x => x.SaleId == sale.Id, ct))
            throw new DomainException("Revisa la factura y sus devoluciones antes de revertir el cobro.");
        var code = await db.CashSessions.Where(x => x.Id == original.CashSessionId).Select(x => x.RegisterCode).SingleOrDefaultAsync(ct)
            ?? throw new DomainException("El recibo no pertenece a una caja.");
        var register = await db.PosRegisters.FromSqlInterpolated(
            $"SELECT * FROM PosRegisters WHERE TenantId={tenant} AND Code={code} AND IsActive=1 FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException("Terminal inactiva.");
        await PosRegisterAccess.EnsureUserCanUseAsync(db, tenant, register.Id, actor, ct);
        var session = await db.CashSessions.FromSqlInterpolated(
            $"SELECT * FROM CashSessions WHERE TenantId={tenant} AND Id={original.CashSessionId} FOR UPDATE").SingleAsync(ct);
        if (session.Status != CashSessionStatus.Open) throw new DomainException("El turno del recibo ya cerró.");
        var entry = await db.JournalEntries.Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.SourceType == "CUSTOMERRECEIPT" && x.SourceId == original.Id, ct);
        if (entry == null || entry.TotalDebit != original.Amount || entry.TotalCredit != original.Amount)
            throw new DomainException("El asiento no concilia con el recibo original.");
        await RequireCollectionAsync(db, actor, TenantPermissions.ReceivablesHistory, ct);
        await RequireCollectionAsync(db, actor, TenantPermissions.ReceiptReverse, ct);
        var reversal = original.ReverseCash(actor, reason, register.NextCashReceiptNumber());
        db.CustomerReceipts.Add(reversal);
        var description = $"Reversión {original.Number} · {sale.Number}";
        db.JournalEntries.Add(new JournalEntry(tenant, $"REV-{reversal.Id:N}",
            DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), description, actor,
            entry.Lines.Select(l => new JournalEntryLine(tenant, l.AccountId, l.AccountCode, l.AccountName,
                l.Credit, l.Debit, reversal.Reference, l.CostCenterId, l.CostCenterCode, l.CostCenterName)),
            "CUSTOMERRECEIPT", reversal.Id));
        db.CashMovements.Add(new CashMovement(tenant, session.Id, actor, CashMovementKind.CashOut,
            original.Amount, description, number: reversal.Number));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return reversal.Number;
    }
}
