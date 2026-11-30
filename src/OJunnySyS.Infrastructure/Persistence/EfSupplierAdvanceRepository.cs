using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfSupplierAdvanceRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess,
    ILogger<EfSupplierAdvanceRepository> logger) : ISupplierAdvanceRepository
{
    public async Task<IReadOnlyList<SupplierAdvanceBalanceDto>> GetAvailableAsync(string? search,
        CancellationToken cancellationToken = default)
    {
        await using var db = await OpenTenantContextAsync(cancellationToken);
        var query = db.SupplierAdvances.AsNoTracking().Select(advance => new
        {
            advance.Id, advance.Number, advance.SupplierId, advance.SupplierName, advance.Amount, advance.Method,
            advance.Reference, advance.IssuedOn, advance.PaidByUserId, advance.CreatedAtUtc,
            AppliedAmount = db.SupplierAdvanceApplications.AsNoTracking().Where(application => application.SupplierAdvanceId == advance.Id)
                .Select(application => (decimal?)application.Amount).Sum() ?? 0m
        });
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Number.Contains(term) || x.SupplierName.Contains(term) || (x.Reference != null && x.Reference.Contains(term)));
        }
        var rows = await query.Where(x => x.Amount - x.AppliedAmount > 0).OrderByDescending(x => x.IssuedOn)
            .ThenBy(x => x.Number).Take(200).ToListAsync(cancellationToken);
        return rows.Select(x => new SupplierAdvanceBalanceDto(x.Id, x.Number, x.SupplierId, x.SupplierName,
            x.Amount, x.AppliedAmount, x.Amount - x.AppliedAmount, x.Method, x.Reference, x.IssuedOn,
            x.PaidByUserId, x.CreatedAtUtc)).ToArray();
    }

    public async Task<IReadOnlyList<SupplierCreditInvoiceOptionDto>> GetOpenInvoicesForSupplierAsync(Guid supplierId,
        CancellationToken cancellationToken = default)
    {
        if (supplierId == Guid.Empty) throw new DomainException("Selecciona un proveedor válido.");
        await using var db = await OpenTenantContextAsync(cancellationToken);
        var rows = await db.SupplierInvoices.AsNoTracking().Where(invoice => invoice.SupplierId == supplierId)
            .Select(invoice => new
            {
                invoice.Id, invoice.InvoiceNumber, invoice.DueDate, invoice.Total,
                BalanceDue = invoice.Total
                    - (db.SupplierPayments.AsNoTracking().Where(payment => payment.SupplierInvoiceId == invoice.Id)
                        .Select(payment => (decimal?)payment.Amount).Sum() ?? 0m)
                    - (db.SupplierCreditNotes.AsNoTracking().Where(note => note.SupplierInvoiceId == invoice.Id)
                        .Select(note => (decimal?)note.AppliedToInvoiceAmount).Sum() ?? 0m)
                    - (db.SupplierCreditApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                        .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
                    - (db.SupplierAdvanceApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                        .Select(application => (decimal?)application.Amount).Sum() ?? 0m)
            })
            .Where(x => x.BalanceDue > 0).OrderBy(x => x.DueDate).ThenBy(x => x.InvoiceNumber).Take(200).ToListAsync(cancellationToken);
        return rows.Select(x => new SupplierCreditInvoiceOptionDto(x.Id, x.InvoiceNumber, x.DueDate, x.Total, x.BalanceDue)).ToArray();
    }

    public async Task<IReadOnlyList<SupplierAdvanceApplicationHistoryDto>> GetRecentApplicationsAsync(int limit,
        CancellationToken cancellationToken = default)
    {
        await using var db = await OpenTenantContextAsync(cancellationToken);
        return await (from application in db.SupplierAdvanceApplications.AsNoTracking()
                      join advance in db.SupplierAdvances.AsNoTracking()
                          on new { application.TenantId, Id = application.SupplierAdvanceId } equals new { advance.TenantId, advance.Id }
                      join invoice in db.SupplierInvoices.AsNoTracking()
                          on new { application.TenantId, Id = application.SupplierInvoiceId } equals new { invoice.TenantId, invoice.Id }
                      orderby application.AppliedOn descending, application.CreatedAtUtc descending
                      select new SupplierAdvanceApplicationHistoryDto(application.Id, advance.Number, advance.SupplierName,
                          invoice.InvoiceNumber, application.Amount, application.AppliedOn, application.ActorUserId, application.CreatedAtUtc))
            .Take(Math.Clamp(limit, 1, 100)).ToListAsync(cancellationToken);
    }

    public async Task<SupplierAdvance> RegisterAsync(CreateSupplierAdvanceRequest request, Guid actorId, DateOnly today,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario que registra el anticipo no coincide con la sesión autenticada.");
        if (request.IdempotencyKey == Guid.Empty || request.SupplierId == Guid.Empty || request.Amount <= 0m
            || request.Amount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("Indica el proveedor, una clave de idempotencia y un monto válido.");

        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await OpenTenantContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.SupplierAdvances.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);
        if (existing is not null)
        {
            if (existing.SupplierId == request.SupplierId && existing.Amount == request.Amount && existing.Method == request.Method
                && existing.Reference == NormalizeReference(request.Reference) && existing.RegisterCode == registerCode)
            {
                await transaction.CommitAsync(cancellationToken);
                return existing;
            }
            throw new DomainException("La clave de idempotencia ya corresponde a otro anticipo.");
        }

        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == request.SupplierId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El proveedor no existe o está inactivo.");
        CashSession? cashSession = null;
        PosRegister? register = null;
        if (request.Method == SupplierPaymentMethod.Cash)
        {
            register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {registerCode} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("El terminal seleccionado no existe o está inactivo.");
            cashSession = await db.CashSessions.FromSqlInterpolated(
                    $"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("Para pagar en efectivo debe estar abierto el turno del terminal seleccionado.");
        }
        var paymentCode = request.Method switch
        {
            SupplierPaymentMethod.Cash => "1000",
            SupplierPaymentMethod.BankTransfer or SupplierPaymentMethod.Check => "1010",
            SupplierPaymentMethod.Card => "1020",
            _ => "1030"
        };
        var accounts = await db.ChartAccounts.Where(x => (x.Code == paymentCode || x.Code == "1210") && x.IsActive)
            .ToDictionaryAsync(x => x.Code, cancellationToken);
        if (!accounts.TryGetValue(paymentCode, out var paymentAccount) || !paymentAccount.CanReceivePayments
            || !accounts.TryGetValue("1210", out var advancesAccount))
            throw new DomainException("Activa la cuenta de créditos a proveedores y la cuenta que recibirá el pago.");

        var advanceId = Guid.NewGuid();
        var advanceNumber = $"ADV-{advanceId:N}";
        var advance = new SupplierAdvance(tenantId, supplier.Id, supplier.Name, advanceNumber, actorId, request.IdempotencyKey,
            request.Amount, request.Method, request.Reference, cashSession?.Id, paymentAccount.Id, registerCode, today);
        db.SupplierAdvances.Add(advance);
        db.JournalEntries.Add(new JournalEntry(tenantId, $"ANT-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40], today,
            $"Anticipo al proveedor {supplier.Name}", actorId,
            [new JournalEntryLine(tenantId, advancesAccount.Id, advancesAccount.Code, advancesAccount.Name, request.Amount, 0,
                 $"Anticipo {advance.Number} · {supplier.Name}"),
             new JournalEntryLine(tenantId, paymentAccount.Id, paymentAccount.Code, paymentAccount.Name, 0, request.Amount,
                 $"Salida {request.Method} · anticipo {advance.Number}")], "SUPPLIERADVANCE", advance.Id));
        if (cashSession is not null)
            db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, actorId, CashMovementKind.CashOut,
                request.Amount, $"Anticipo a proveedor · {advance.Number}", number: register!.NextCashExpenseNumber()));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo registrar el anticipo al proveedor {SupplierId}.", supplier.Id);
            throw new DomainException("No se pudo registrar el anticipo ni su asiento contable; verifica la clave y vuelve a intentar.");
        }
        await transaction.CommitAsync(cancellationToken);
        return advance;
    }

    public async Task<SupplierAdvanceApplication> ApplyAsync(CreateSupplierAdvanceApplicationRequest request, Guid actorId,
        DateOnly today, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (actorId == Guid.Empty || actorId != tenantContext.CurrentUserId)
            throw new DomainException("El usuario que aplica el anticipo no coincide con la sesión autenticada.");
        if (request.IdempotencyKey == Guid.Empty || request.SupplierAdvanceId == Guid.Empty || request.SupplierInvoiceId == Guid.Empty
            || request.Amount <= 0m || request.Amount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("Indica el anticipo, la factura y un monto válido para aplicar.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await OpenTenantContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var fingerprint = string.Join('|', request.SupplierAdvanceId.ToString("N"), request.SupplierInvoiceId.ToString("N"),
            request.Amount.ToString("0.00", CultureInfo.InvariantCulture));
        var duplicate = await db.SupplierAdvanceApplications.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (duplicate is not null)
        {
            if (duplicate.SupplierAdvanceId != request.SupplierAdvanceId || duplicate.SupplierInvoiceId != request.SupplierInvoiceId
                || duplicate.Amount != request.Amount || duplicate.RequestFingerprint != fingerprint)
                throw new DomainException("La clave ya corresponde a otra aplicación de anticipo.");
            await transaction.CommitAsync(cancellationToken);
            return duplicate;
        }
        var advance = await db.SupplierAdvances.FromSqlInterpolated(
                $"SELECT * FROM SupplierAdvances WHERE TenantId = {tenantId} AND Id = {request.SupplierAdvanceId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El anticipo no existe en esta empresa.");
        var invoice = await db.SupplierInvoices.FromSqlInterpolated(
                $"SELECT * FROM SupplierInvoices WHERE TenantId = {tenantId} AND Id = {request.SupplierInvoiceId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La factura destino no existe en esta empresa.");
        if (invoice.SupplierId != advance.SupplierId) throw new DomainException("El anticipo y la factura deben pertenecer al mismo proveedor.");
        var used = await db.SupplierAdvanceApplications.AsNoTracking().Where(x => x.SupplierAdvanceId == advance.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        if (request.Amount > advance.Amount - used) throw new DomainException("El monto supera el saldo disponible del anticipo.");
        var paid = await db.SupplierPayments.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        var noteCredits = (await db.SupplierCreditNotes.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.AppliedToInvoiceAmount).SumAsync(cancellationToken) ?? 0m)
            + (await db.SupplierCreditApplications.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
                .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m);
        var advanceApplications = await db.SupplierAdvanceApplications.AsNoTracking().Where(x => x.SupplierInvoiceId == invoice.Id)
            .Select(x => (decimal?)x.Amount).SumAsync(cancellationToken) ?? 0m;
        if (request.Amount > invoice.Total - paid - noteCredits - advanceApplications)
            throw new DomainException("El monto supera el saldo abierto de la factura.");
        var payable = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "2000" && x.IsActive, cancellationToken)
            ?? throw new DomainException("La cuenta de CxP está inactiva o no existe.");
        var advanceAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "1210" && x.IsActive, cancellationToken)
            ?? throw new DomainException("La cuenta de créditos y anticipos a proveedores está inactiva o no existe.");
        var application = new SupplierAdvanceApplication(tenantId, advance.Id, invoice.Id, advance.SupplierId,
            request.Amount, today, actorId, request.IdempotencyKey, fingerprint);
        db.SupplierAdvanceApplications.Add(application);
        db.JournalEntries.Add(new JournalEntry(tenantId, $"AAP-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40], today,
            $"Aplicación de anticipo {advance.Number} a factura {invoice.InvoiceNumber}", actorId,
            [new JournalEntryLine(tenantId, payable.Id, payable.Code, payable.Name, request.Amount, 0,
                 $"Anticipo {advance.Number} · factura {invoice.InvoiceNumber}"),
             new JournalEntryLine(tenantId, advanceAccount.Id, advanceAccount.Code, advanceAccount.Name, 0, request.Amount,
                 $"Aplicación de anticipo {advance.Number}")], "SUPPLIERADVANCEAPPLICATION", application.Id));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo aplicar el anticipo {SupplierAdvanceId} a la factura {SupplierInvoiceId}.", advance.Id, invoice.Id);
            throw new DomainException("No se pudo aplicar el anticipo; verifica su saldo disponible y vuelve a intentar.");
        }
        await transaction.CommitAsync(cancellationToken);
        return application;
    }

    private async Task<StoreDbContext> OpenTenantContextAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, ct);
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private static string? NormalizeReference(string? reference) => string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
}
