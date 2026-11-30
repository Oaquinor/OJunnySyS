using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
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

public sealed partial class EfPurchaseOrderRepository
{
    public async Task<PurchaseOrder> RecordSupplierPaymentAsync(Guid purchaseOrderId, Guid paidByUserId, CreateSupplierPaymentRequest request, CancellationToken cancellationToken = default)
    {
        if (request.IdempotencyKey == Guid.Empty) throw new DomainException("La clave del pago es obligatoria.");
        if (paidByUserId == Guid.Empty) throw new DomainException("No se pudo identificar al usuario que registra el pago.");
        if (request.SupplierInvoiceId is null || request.SupplierInvoiceId == Guid.Empty)
            throw new DomainException("Selecciona una factura abierta. Los anticipos a proveedores se registran desde su módulo de anticipos.");
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var order = await db.PurchaseOrders
            .FromSqlInterpolated($"SELECT * FROM PurchaseOrders WHERE Id = {purchaseOrderId} AND TenantId = {tenantId} FOR UPDATE")
            .Include(x => x.Lines)
            .Include(x => x.Payments)
            .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La orden de compra no existe.");
        var registerCode = PosRegister.NormalizeCode(request.RegisterCode);

        var existingPayment = await db.SupplierPayments.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (existingPayment is not null)
        {
            var sameRequest = existingPayment.PurchaseOrderId == order.Id
                && existingPayment.Amount == decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero)
                && existingPayment.Method == request.Method
                && existingPayment.RegisterCode == registerCode
                && existingPayment.Reference == (string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim())
                && existingPayment.SupplierInvoiceId == request.SupplierInvoiceId;
            if (sameRequest) return order;
            throw new DomainException("La clave de idempotencia ya corresponde a otro pago.");
        }

        var supplierInvoiceId = request.SupplierInvoiceId.Value;
        var invoice = await db.SupplierInvoices
            .FromSqlInterpolated($"SELECT * FROM SupplierInvoices WHERE TenantId = {tenantId} AND Id = {supplierInvoiceId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La factura del proveedor no existe en esta empresa.");
        if (invoice.PurchaseOrderId != order.Id)
            throw new DomainException("La factura seleccionada no pertenece a la orden de compra.");
        var allocated = await db.SupplierPayments.AsNoTracking()
            .Where(payment => payment.SupplierInvoiceId == invoice.Id)
            .Select(payment => (decimal?)payment.Amount).SumAsync(cancellationToken) ?? 0m;
        var credited = (await db.SupplierCreditNotes.AsNoTracking().Where(note => note.SupplierInvoiceId == invoice.Id)
            .Select(note => (decimal?)note.AppliedToInvoiceAmount).SumAsync(cancellationToken) ?? 0m)
            + (await db.SupplierCreditApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                .Select(application => (decimal?)application.Amount).SumAsync(cancellationToken) ?? 0m)
            + (await db.SupplierAdvanceApplications.AsNoTracking().Where(application => application.SupplierInvoiceId == invoice.Id)
                .Select(application => (decimal?)application.Amount).SumAsync(cancellationToken) ?? 0m);
        if (request.Amount > invoice.Total - allocated - credited)
            throw new DomainException("El pago supera el saldo pendiente de la factura del proveedor.");

        CashSession? cashSession = null;
        PosRegister? register = null;
        if (request.Method == SupplierPaymentMethod.Cash)
        {
            register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {registerCode} AND IsActive = 1 FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("El terminal seleccionado no existe o está inactivo.");
            cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {registerCode} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("Para pagar en efectivo debe estar abierto el turno del terminal seleccionado.");
        }

        var ledgerCode = request.Method switch
        {
            SupplierPaymentMethod.Cash => "1000",
            SupplierPaymentMethod.BankTransfer or SupplierPaymentMethod.Check => "1010",
            SupplierPaymentMethod.Card => "1020",
            _ => "1030"
        };
        var paymentAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == ledgerCode && x.IsActive, cancellationToken);
        if (paymentAccount is null || !paymentAccount.CanReceivePayments)
            throw new DomainException("Activa una cuenta de caja, banco o saldo de pago para registrar abonos a proveedores.");
        var payment = new SupplierPayment(tenantId, order.Id, paidByUserId, request.IdempotencyKey, request.Amount,
            request.Method, request.Reference, cashSession?.Id, paymentAccount.Id, registerCode, request.SupplierInvoiceId);
        order.RecordPayment(payment);
        db.SupplierPayments.Add(payment);
        var payableAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "2000" && x.IsActive, cancellationToken)
            ?? throw new DomainException("La cuenta de cuentas por pagar está inactiva o no existe.");
        var paymentEntry = new JournalEntry(tenantId, $"PAG-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40],
            DateOnly.FromDateTime(businessClock.ToBusinessTime(businessClock.UtcNow).DateTime), $"Pago a proveedor {order.Number}", paidByUserId,
            [new JournalEntryLine(tenantId, payableAccount.Id, payableAccount.Code, payableAccount.Name, payment.Amount, 0, $"Abono · {order.SupplierName}"),
             new JournalEntryLine(tenantId, paymentAccount.Id, paymentAccount.Code, paymentAccount.Name, 0, payment.Amount, $"Pago {request.Method} · {order.Number}")],
            "SUPPLIERPAYMENT", payment.Id);
        db.JournalEntries.Add(paymentEntry);
        if (cashSession is not null)
            db.CashMovements.Add(new CashMovement(tenantId, cashSession.Id, paidByUserId, CashMovementKind.CashOut,
                payment.Amount, $"Pago a proveedor · {order.Number}", number: register!.NextCashExpenseNumber()));

        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "No se pudo persistir el pago de proveedor {PurchaseOrderId}.", purchaseOrderId);
            throw new DomainException("El pago no se pudo registrar; verifica si la clave ya se usó e inténtalo de nuevo.");
        }
        await transaction.CommitAsync(cancellationToken);
        return order;
    }
}
