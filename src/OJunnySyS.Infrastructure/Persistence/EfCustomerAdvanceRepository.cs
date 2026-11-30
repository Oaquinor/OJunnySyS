using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfCustomerAdvanceRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess,
    ILogger<EfCustomerAdvanceRepository> logger) : ICustomerAdvanceRepository
{
    public async Task<IReadOnlyList<CustomerAdvanceBalanceDto>> GetAvailableAsync(string? search, CancellationToken ct = default)
    {
        await using var db = await OpenTenantContextAsync(ct);
        var query = db.CustomerAdvances.AsNoTracking().Select(advance => new
        {
            advance.Id, advance.Number, advance.CustomerId, advance.CustomerName, advance.Amount, advance.MethodName,
            advance.MethodType, advance.Reference, advance.IssuedOn, advance.ReceivedByUserId, advance.CreatedAtUtc,
            AppliedAmount = db.CustomerAdvanceApplications.AsNoTracking().Where(application => application.CustomerAdvanceId == advance.Id)
                .Select(application => (decimal?)application.Amount).Sum() ?? 0m
        });
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Number.Contains(term) || x.CustomerName.Contains(term)
                || (x.Reference != null && x.Reference.Contains(term)));
        }
        var rows = await query.Where(x => x.Amount - x.AppliedAmount > 0).OrderByDescending(x => x.IssuedOn)
            .ThenBy(x => x.Number).Take(200).ToListAsync(ct);
        return rows.Select(x => new CustomerAdvanceBalanceDto(x.Id, x.Number, x.CustomerId, x.CustomerName,
            x.Amount, x.AppliedAmount, x.Amount - x.AppliedAmount, x.MethodName, x.MethodType, x.Reference,
            x.IssuedOn, x.ReceivedByUserId, x.CreatedAtUtc)).ToArray();
    }

    public async Task<IReadOnlyList<CustomerAdvanceInvoiceOptionDto>> GetOpenSalesAsync(Guid customerId, CancellationToken ct = default)
    {
        if (customerId == Guid.Empty) throw new DomainException("Selecciona un cliente válido.");
        await using var db = await OpenTenantContextAsync(ct);
        var query = db.Sales.AsNoTracking().Where(sale => sale.CustomerId == customerId
            && sale.PaymentMethod == PaymentMethod.Credit && sale.Status == SaleStatus.Completed)
            .Select(sale => new
            {
                sale.Id, sale.Number, sale.DueDate, sale.Total,
                BalanceDue = sale.Total
                    - (db.SalePayments.AsNoTracking().Where(payment => payment.SaleId == sale.Id).Select(payment => (decimal?)payment.Amount).Sum() ?? 0m)
                    - (db.CustomerReceipts.AsNoTracking().Where(receipt => receipt.SaleId == sale.Id).Select(receipt => (decimal?)receipt.Amount).Sum() ?? 0m)
                    - (db.SaleReturns.AsNoTracking().Where(returned => returned.SaleId == sale.Id).Select(returned => (decimal?)returned.Total).Sum() ?? 0m)
                    - (db.CustomerAdvanceApplications.AsNoTracking().Where(application => application.SaleId == sale.Id).Select(application => (decimal?)application.Amount).Sum() ?? 0m)
            });
        return await query.Where(x => x.BalanceDue > 0).OrderBy(x => x.DueDate).ThenBy(x => x.Number)
            .Take(200).Select(x => new CustomerAdvanceInvoiceOptionDto(x.Id, x.Number, x.DueDate, x.Total, x.BalanceDue))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerAdvanceApplicationHistoryDto>> GetRecentApplicationsAsync(int limit, CancellationToken ct = default)
    {
        await using var db = await OpenTenantContextAsync(ct);
        return await (from application in db.CustomerAdvanceApplications.AsNoTracking()
            join advance in db.CustomerAdvances.AsNoTracking() on new { application.TenantId, Id = application.CustomerAdvanceId } equals new { advance.TenantId, advance.Id }
            join sale in db.Sales.AsNoTracking() on new { application.TenantId, Id = application.SaleId } equals new { sale.TenantId, sale.Id }
            orderby application.AppliedOn descending, application.CreatedAtUtc descending
            select new CustomerAdvanceApplicationHistoryDto(application.Id, advance.Number, advance.CustomerName,
                sale.Id, sale.Number, application.Amount, application.AppliedOn, application.ActorUserId, application.CreatedAtUtc))
            .Take(Math.Clamp(limit, 1, 100)).ToListAsync(ct);
    }

    public async Task<CustomerAdvance> RegisterAsync(CreateCustomerAdvanceRequest request, Guid actorId, DateOnly today, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario que registra el anticipo no coincide con la sesión autenticada.");
        if (request.IdempotencyKey == Guid.Empty || request.CustomerId == Guid.Empty || request.PaymentMethodId == Guid.Empty
            || request.Amount <= 0m || request.Amount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("Indica un cliente, medio de pago, clave única y monto positivo válido.");
        if (request.Reference?.Trim().Length > 120) throw new DomainException("La referencia no puede superar 120 caracteres.");

        var tenantId = tenantContext.GetRequiredTenantId();
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        await using var db = await OpenTenantContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.CustomerAdvances.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        var normalizedReference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();
        if (existing is not null)
        {
            if (existing.CustomerId == request.CustomerId && existing.Amount == request.Amount && existing.PaymentMethodId == request.PaymentMethodId
                && existing.Reference == normalizedReference && existing.RegisterCode == registerCode)
            { await transaction.CommitAsync(ct); return existing; }
            throw new DomainException("La clave de idempotencia ya corresponde a otro anticipo.");
        }

        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == request.CustomerId && x.IsActive, ct)
            ?? throw new DomainException("El cliente no existe o está inactivo en esta empresa.");
        var method = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == request.PaymentMethodId && x.IsActive, ct)
            ?? throw new DomainException("El medio de cobro no existe o está inactivo.");
        if (method.LedgerAccountId is not { } ledgerId) throw new DomainException("Configura una cuenta contable para el medio de cobro.");
        var paymentAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == ledgerId && x.IsActive
            && x.Type == AccountType.Asset && x.Code.StartsWith("10"), ct)
            ?? throw new DomainException("La cuenta del medio de cobro debe ser una cuenta activa de efectivo, banco o valores por liquidar.");
        var advanceAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "2300" && x.IsActive, ct)
            ?? throw new DomainException("Activa la cuenta contable de anticipos recibidos de clientes.");
        CashSession? cashSession = null;
        PosRegister? register = null;
        if (method.Type == PaymentMethodType.Cash)
        {
            register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {registerCode} AND IsActive = 1 FOR UPDATE")
                .SingleOrDefaultAsync(ct) ?? throw new DomainException("El terminal de caja no existe o está inactivo.");
            await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, actorId, ct);
            cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE")
                .SingleOrDefaultAsync(ct) ?? throw new DomainException("Abre el turno de la terminal seleccionada para recibir efectivo.");
        }
        var id = Guid.NewGuid();
        var advance = new CustomerAdvance(tenantId, customer.Id, customer.FullName, $"AC-{id:N}"[..35], actorId,
            request.IdempotencyKey, method.Id, method.Name, method.Type, request.Amount, normalizedReference,
            paymentAccount.Id, cashSession?.Id, registerCode, today);
        db.CustomerAdvances.Add(advance);
        db.JournalEntries.Add(new JournalEntry(tenantId, $"ANTC-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{id:N}"[..40], today,
            $"Anticipo recibido de {customer.FullName}", actorId,
            [new JournalEntryLine(tenantId, paymentAccount.Id, paymentAccount.Code, paymentAccount.Name, request.Amount, 0,
                 $"Entrada {method.Name} · anticipo {advance.Number}"),
             new JournalEntryLine(tenantId, advanceAccount.Id, advanceAccount.Code, advanceAccount.Name, 0, request.Amount,
                 $"Anticipo recibido · {customer.FullName}")], "CUSTOMERADVANCE", advance.Id));
        if (cashSession is not null)
            db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, actorId, CashMovementKind.CashIn,
                request.Amount, $"Anticipo de cliente · {advance.Number}", number: register!.NextCashReceiptNumber()));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo registrar el anticipo del cliente {CustomerId}.", customer.Id);
            throw new DomainException("No se pudo registrar el anticipo ni su asiento contable; revisa la clave e inténtalo de nuevo.");
        }
        await transaction.CommitAsync(ct);
        return advance;
    }

    public async Task<CustomerAdvanceApplication> ApplyAsync(CreateCustomerAdvanceApplicationRequest request, Guid actorId, DateOnly today, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario que aplica el anticipo no coincide con la sesión autenticada.");
        if (request.IdempotencyKey == Guid.Empty || request.CustomerAdvanceId == Guid.Empty || request.SaleId == Guid.Empty
            || request.Amount <= 0m || request.Amount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("Indica el anticipo, venta, clave única y monto válido para aplicar.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await OpenTenantContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var fingerprint = string.Join('|', request.CustomerAdvanceId.ToString("N"), request.SaleId.ToString("N"), request.Amount.ToString("0.00", CultureInfo.InvariantCulture));
        var duplicate = await db.CustomerAdvanceApplications.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (duplicate is not null)
        {
            if (duplicate.CustomerAdvanceId != request.CustomerAdvanceId || duplicate.SaleId != request.SaleId
                || duplicate.Amount != request.Amount || duplicate.RequestFingerprint != fingerprint)
                throw new DomainException("La clave ya corresponde a otra aplicación de anticipo.");
            await transaction.CommitAsync(ct); return duplicate;
        }
        var advance = await db.CustomerAdvances.FromSqlInterpolated($"SELECT * FROM CustomerAdvances WHERE TenantId = {tenantId} AND Id = {request.CustomerAdvanceId} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw new DomainException("El anticipo no existe en esta empresa.");
        var sale = await db.Sales.FromSqlInterpolated($"SELECT * FROM Sales WHERE TenantId = {tenantId} AND Id = {request.SaleId} FOR UPDATE")
            .AsSplitQuery().Include(x => x.Payments).Include(x => x.Receipts).Include(x => x.Returns)
            .SingleOrDefaultAsync(ct) ?? throw new DomainException("La factura de venta no existe en esta empresa.");
        if (sale.Status != SaleStatus.Completed || sale.PaymentMethod != PaymentMethod.Credit || sale.CustomerId != advance.CustomerId)
            throw new DomainException("El anticipo solo puede aplicarse a una cuenta de crédito abierta del mismo cliente.");
        var used = await db.CustomerAdvanceApplications.AsNoTracking().Where(x => x.CustomerAdvanceId == advance.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(ct) ?? 0m;
        if (request.Amount > advance.Amount - used) throw new DomainException("El monto supera el saldo disponible del anticipo.");
        var saleApplications = await db.CustomerAdvanceApplications.AsNoTracking().Where(x => x.SaleId == sale.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(ct) ?? 0m;
        if (request.Amount > sale.BalanceDue - saleApplications) throw new DomainException("El monto supera el saldo pendiente de la cuenta.");
        var accounts = await db.ChartAccounts.Where(x => x.IsActive && (x.Code == "1100" || x.Code == "2300")).ToDictionaryAsync(x => x.Code, ct);
        if (!accounts.TryGetValue("1100", out var receivable) || !accounts.TryGetValue("2300", out var advanceAccount))
            throw new DomainException("Activa las cuentas contables de cuentas por cobrar y anticipos de clientes.");
        var application = new CustomerAdvanceApplication(tenantId, advance.Id, sale.Id, advance.CustomerId,
            request.Amount, today, actorId, request.IdempotencyKey, fingerprint);
        db.CustomerAdvanceApplications.Add(application);
        db.JournalEntries.Add(new JournalEntry(tenantId, $"AAPC-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{application.Id:N}"[..40], today,
            $"Aplicación de anticipo {advance.Number} a cuenta {sale.Number}", actorId,
            [new JournalEntryLine(tenantId, advanceAccount.Id, advanceAccount.Code, advanceAccount.Name, request.Amount, 0,
                 $"Aplicación de anticipo {advance.Number} · {sale.Number}"),
             new JournalEntryLine(tenantId, receivable.Id, receivable.Code, receivable.Name, 0, request.Amount,
                 $"Cuenta por cobrar · {sale.Number}")], "CUSTOMERADVANCEAPPLICATION", application.Id));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo aplicar el anticipo {AdvanceId} a la venta {SaleId}.", advance.Id, sale.Id);
            throw new DomainException("No se pudo aplicar el anticipo; verifica los saldos e inténtalo de nuevo.");
        }
        await transaction.CommitAsync(ct);
        return application;
    }

    private async Task<StoreDbContext> OpenTenantContextAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, ct);
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantId; db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }
}
