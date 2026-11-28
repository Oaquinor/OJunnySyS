using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed partial class EfStoreRepository
{
    public async Task<CashSessionDto?> GetCurrentCashSessionAsync(string registerCode = "MAIN", CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        registerCode = PosRegister.NormalizeCode(registerCode);
        var session = await db.CashSessions.AsNoTracking()
            .Where(x => x.RegisterCode == registerCode && x.Status == CashSessionStatus.Open)
            .OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        return session is null ? null : await MapCashSessionAsync(db, session, cancellationToken);
    }

    public async Task<IReadOnlyList<CashSessionDto>> GetRecentCashSessionsAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var sessions = await db.CashSessions.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(count, 1, 50)).ToListAsync(cancellationToken);
        var result = new List<CashSessionDto>(sessions.Count);
        foreach (var session in sessions) result.Add(await MapCashSessionAsync(db, session, cancellationToken));
        return result;
    }

    public async Task<IReadOnlyList<CashSessionDto>> GetCashSessionsInPeriodAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var sessions = await db.CashSessions.AsNoTracking().Where(x => x.CreatedAtUtc >= from && x.CreatedAtUtc < to)
            .OrderByDescending(x => x.CreatedAtUtc).Take(5000).ToListAsync(cancellationToken);
        var result = new List<CashSessionDto>(sessions.Count);
        foreach (var session in sessions) result.Add(await MapCashSessionAsync(db, session, cancellationToken));
        return result;
    }

    public async Task<CashSessionDto> OpenCashSessionAsync(Guid userId, OpenCashSessionRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        if (!await db.PosRegisters.AnyAsync(x => x.Code == registerCode && x.IsActive, cancellationToken))
            throw new DomainException("El terminal seleccionado no existe o está inactivo.");
        if (await db.CashSessions.AnyAsync(x => x.RegisterCode == registerCode && x.Status == CashSessionStatus.Open, cancellationToken))
            throw new DomainException("Este terminal ya tiene un turno abierto.");
        var session = new CashSession(tenantId, registerCode, request.OpeningFloat, userId);
        db.CashSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapCashSessionAsync(db, session, cancellationToken);
    }

    public async Task<CashSessionDto> RecordCashMovementAsync(Guid sessionId, Guid userId, CashMovementRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var session = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE Id = {sessionId} AND TenantId = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La sesión de caja no existe.");
        if (request.IdempotencyKey == Guid.Empty) throw new DomainException("La clave del movimiento de caja es obligatoria.");
        var previous = await db.CashMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (previous is not null)
        {
            if (previous.SessionId != session.Id || previous.Kind != request.Kind || previous.Amount != request.Amount ||
                !string.Equals(previous.Description, request.Description?.Trim(), StringComparison.Ordinal) || previous.CashPaymentMethodId != request.CashPaymentMethodId ||
                previous.CounterAccountId != request.CounterAccountId)
                throw new DomainException("La clave de idempotencia ya se usó para otro movimiento.");
            await transaction.CommitAsync(cancellationToken);
            return await MapCashSessionAsync(db, session, cancellationToken);
        }
        if (session.Status != CashSessionStatus.Open) throw new DomainException("La caja está cerrada y no admite movimientos.");
        var paymentMethod = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == request.CashPaymentMethodId && x.Type == PaymentMethodType.Cash, cancellationToken)
            ?? throw new DomainException("Selecciona un medio de pago de efectivo activo de la empresa.");
        if (!paymentMethod.IsActive || paymentMethod.LedgerAccountId is not { } cashAccountId)
            throw new DomainException("Configura una cuenta contable activa para el medio de pago de efectivo seleccionado.");
        var accounts = await db.ChartAccounts.Where(x => (x.Id == cashAccountId || x.Id == request.CounterAccountId) && x.IsActive).ToDictionaryAsync(x => x.Id, cancellationToken);
        if (accounts.Count != (cashAccountId == request.CounterAccountId ? 1 : 2))
            throw new DomainException("Selecciona cuentas contables activas de esta empresa.");
        var cashAccount = accounts[cashAccountId];
        var counterAccount = accounts[request.CounterAccountId];
        ValidateCashLedgerAccount(cashAccount);
        if (cashAccount.Id == counterAccount.Id) throw new DomainException("La contrapartida debe ser distinta de la cuenta de efectivo.");
        var movement = new CashMovement(tenantId, session.Id, userId, request.Kind, request.Amount, request.Description,
            request.IdempotencyKey, paymentMethod.Id, counterAccount.Id);
        db.CashMovements.Add(movement);
        var entryDate = DateOnly.FromDateTime(businessClock.ToBusinessTime(movement.CreatedAtUtc).DateTime);
        var debitAccount = request.Kind == CashMovementKind.CashIn ? cashAccount : counterAccount;
        var creditAccount = request.Kind == CashMovementKind.CashIn ? counterAccount : cashAccount;
        var entryNumber = $"CM-{entryDate:yyyyMMdd}-{movement.Id:N}"[..35];
        db.JournalEntries.Add(new JournalEntry(tenantId, entryNumber, entryDate,
            $"{(request.Kind == CashMovementKind.CashIn ? "Entrada" : "Retiro")} de caja · {session.RegisterCode}", userId,
            [new JournalEntryLine(tenantId, debitAccount.Id, debitAccount.Code, debitAccount.Name, movement.Amount, 0m, movement.Description),
             new JournalEntryLine(tenantId, creditAccount.Id, creditAccount.Code, creditAccount.Name, 0m, movement.Amount, movement.Description)],
            "CASHMOVEMENT", movement.Id));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapCashSessionAsync(db, session, cancellationToken);
    }

    public async Task<CashSessionDto> CloseCashSessionAsync(Guid sessionId, Guid userId, CloseCashSessionRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var session = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE Id = {sessionId} AND TenantId = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La sesión de caja no existe.");
        if (session.Status != CashSessionStatus.Open) throw new DomainException("La caja ya está cerrada.");
        var sales = await GetCashTenderSalesAsync(db, session.Id, cancellationToken);
        var cashIn = await db.CashMovements.AsNoTracking().Where(x => x.SessionId == session.Id && x.Kind == CashMovementKind.CashIn).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var cashOut = await db.CashMovements.AsNoTracking().Where(x => x.SessionId == session.Id && x.Kind == CashMovementKind.CashOut).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        session.Close(userId, session.OpeningFloat + sales + cashIn - cashOut, request.CountedCash);
        if (session.Difference is { } difference && difference != 0m)
        {
            if (request.CashPaymentMethodId is not { } cashPaymentMethodId || request.DifferenceAccountId is not { } differenceAccountId)
                throw new DomainException("Selecciona la cuenta de efectivo y la cuenta de ajuste para contabilizar la diferencia del arqueo.");
            var cashMethod = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == cashPaymentMethodId && x.Type == PaymentMethodType.Cash, cancellationToken)
                ?? throw new DomainException("El medio seleccionado no es una cuenta de efectivo válida de esta empresa.");
            if (!cashMethod.IsActive || cashMethod.LedgerAccountId is not { } cashAccountId)
                throw new DomainException("El medio de efectivo seleccionado debe estar activo y tener cuenta contable.");
            var requiredType = difference > 0m ? AccountType.Revenue : AccountType.Expense;
            var accounts = await db.ChartAccounts.Where(x => (x.Id == cashAccountId || x.Id == differenceAccountId) && x.IsActive).ToDictionaryAsync(x => x.Id, cancellationToken);
            if (accounts.Count != (cashAccountId == differenceAccountId ? 1 : 2)) throw new DomainException("Selecciona cuentas contables activas de esta empresa.");
            var cashAccount = accounts[cashAccountId];
            var adjustmentAccount = accounts[differenceAccountId];
            ValidateCashLedgerAccount(cashAccount);
            if (adjustmentAccount.Type != requiredType || adjustmentAccount.Id == cashAccount.Id)
                throw new DomainException(difference > 0m ? "El sobrante debe registrarse en una cuenta de ingreso activa." : "El faltante debe registrarse en una cuenta de gasto activa.");
            var amount = Math.Abs(difference);
            var entryDate = DateOnly.FromDateTime(businessClock.ToBusinessTime(session.ClosedAtUtc!.Value).DateTime);
            var entryNumber = $"CC-{entryDate:yyyyMMdd}-{session.Id:N}"[..35];
            var lines = difference > 0m
                ? new[] { new JournalEntryLine(tenantId, cashAccount.Id, cashAccount.Code, cashAccount.Name, amount, 0m, $"Sobrante de caja · {session.RegisterCode}"),
                          new JournalEntryLine(tenantId, adjustmentAccount.Id, adjustmentAccount.Code, adjustmentAccount.Name, 0m, amount, $"Sobrante de caja · {session.RegisterCode}") }
                : [new JournalEntryLine(tenantId, adjustmentAccount.Id, adjustmentAccount.Code, adjustmentAccount.Name, amount, 0m, $"Faltante de caja · {session.RegisterCode}"),
                   new JournalEntryLine(tenantId, cashAccount.Id, cashAccount.Code, cashAccount.Name, 0m, amount, $"Faltante de caja · {session.RegisterCode}")];
            db.JournalEntries.Add(new JournalEntry(tenantId, entryNumber, entryDate,
                $"Ajuste de arqueo · {session.RegisterCode}", userId, lines, "CASHCLOSING", session.Id));
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapCashSessionAsync(db, session, cancellationToken);
    }

    private static void ValidateCashLedgerAccount(ChartAccount account)
    {
        if (account.Type != AccountType.Asset || !account.Code.StartsWith("10", StringComparison.Ordinal) || !account.CanReceivePayments)
            throw new DomainException("La cuenta de efectivo debe ser una cuenta activa de caja del grupo 10 que admita cobros.");
    }

    public async Task<SaleReceiptDto?> GetSaleReceiptAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var sale = await db.Sales.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Payments).Include(x => x.Receipts)
            .Include(x => x.Returns).ThenInclude(x => x.Lines).SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken);
        if (sale is null) return null;
        var registerCode = sale.CashSessionId is { } sessionId
            ? await db.CashSessions.AsNoTracking().Where(x => x.Id == sessionId).Select(x => x.RegisterCode).SingleOrDefaultAsync(cancellationToken)
            : null;
        var receiptLines = sale.Lines.Select(x => new ReceiptLineDto(x.Id, x.Sku, x.ProductName, x.Quantity, x.UnitPrice, x.LineTotal,
            x.TaxRate, x.TaxAmount, x.DiscountPercent, x.DiscountAmount)).ToArray();
        var unallocatedTax = sale.TaxAmount - receiptLines.Sum(x => x.TaxAmount);
        if (receiptLines.Length > 0 && unallocatedTax != 0)
            receiptLines[^1] = receiptLines[^1] with { TaxAmount = receiptLines[^1].TaxAmount + unallocatedTax };
        return new SaleReceiptDto(sale.Id, sale.Number, sale.CustomerName, sale.Subtotal, sale.TaxRate, sale.TaxAmount, sale.Total,
            sale.PaymentMethod, sale.Status, sale.CreatedAtUtc, registerCode,
            receiptLines,
            sale.Payments.Select(x => new SalePaymentDto(x.MethodName, x.Type, x.Amount, x.Reference)).ToArray(), sale.SellerName,
            sale.Returns.OrderBy(x => x.CreatedAtUtc).Select(x => new SaleReturnDto(x.Id, x.Number, x.Subtotal, x.TaxAmount, x.Total,
                x.ReceivableCredit, x.RefundAmount, x.CreatedAtUtc, x.Lines.Select(line => new SaleReturnLineDto(line.SaleLineId, line.Sku,
                    line.ProductName, line.Quantity, line.UnitPrice, line.TaxRate, line.LineTotal, line.TaxAmount,
                    line.DiscountPercent, line.DiscountAmount)).ToArray())).ToArray(), sale.BalanceDue, sale.DiscountAmount);
    }

    private static async Task<CashSessionDto> MapCashSessionAsync(StoreDbContext db, CashSession session, CancellationToken cancellationToken)
    {
        var sales = await GetCashTenderSalesAsync(db, session.Id, cancellationToken);
        var cashIn = await db.CashMovements.AsNoTracking().Where(x => x.SessionId == session.Id && x.Kind == CashMovementKind.CashIn).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var cashOut = await db.CashMovements.AsNoTracking().Where(x => x.SessionId == session.Id && x.Kind == CashMovementKind.CashOut).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var movements = await db.CashMovements.AsNoTracking().Where(x => x.SessionId == session.Id).OrderByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync(cancellationToken);
        var expected = session.ExpectedCash ?? decimal.Round(session.OpeningFloat + sales + cashIn - cashOut, 2);
        return new CashSessionDto(session.Id, session.RegisterCode, session.Status, session.OpeningFloat, session.OpenedByUserId, session.OpenedAtUtc,
            sales, cashIn, cashOut, expected, session.ClosedAtUtc, session.CountedCash, session.Difference,
            movements.Select(x => new CashMovementDto(x.Id, x.Kind, x.Amount, x.Description, x.UserId, x.CreatedAtUtc)).ToArray());
    }

    private static async Task<decimal> GetCashTenderSalesAsync(StoreDbContext db, Guid sessionId, CancellationToken ct) =>
        await (from payment in db.SalePayments.AsNoTracking()
         join sale in db.Sales.AsNoTracking() on new { payment.TenantId, payment.SaleId } equals new { sale.TenantId, SaleId = sale.Id }
         where sale.CashSessionId == sessionId && sale.Status == SaleStatus.Completed && payment.Type == PaymentMethodType.Cash
         select (decimal?)payment.Amount).SumAsync(ct) ?? 0m;


}
