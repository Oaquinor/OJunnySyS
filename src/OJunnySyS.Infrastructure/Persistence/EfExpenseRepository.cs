using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfExpenseRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IExpenseRepository
{
    public async Task<IReadOnlyList<Expense>> GetRecentAsync(int take, CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(cancellationToken);
        await using var db = await CreateDbContextAsync(tenantId, userId, cancellationToken);
        return await db.Expenses.AsNoTracking().OrderByDescending(x => x.IssuedOn).ThenByDescending(x => x.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 250)).ToListAsync(cancellationToken);
    }

    public async Task<Expense> CreateAsync(CreateExpenseRequest request, Guid actorId, DateOnly issuedOn, CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = await EnsureAccessAsync(cancellationToken);
        if (actorId != userId) throw new TenantAccessException("El usuario activo no coincide con el responsable del gasto.");
        if (request.IdempotencyKey == Guid.Empty) throw new DomainException("La clave de idempotencia del gasto es obligatoria.");
        if (request.RecurringOccurrenceId is not null && request.ApprovalRequestId is not null)
            throw new DomainException("Un gasto no puede resolver a la vez un vencimiento y una solicitud de aprobación.");
        await using var db = await CreateDbContextAsync(tenantId, userId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");

        var previous = await db.Expenses.SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, cancellationToken);
        if (previous is not null)
        {
            EnsureSameExpense(previous, request, actorId);
            if (request.RecurringOccurrenceId is { } replayOccurrence && replayOccurrence != request.IdempotencyKey)
                throw new DomainException("La clave de idempotencia debe coincidir con el vencimiento recurrente.");
            await transaction.CommitAsync(cancellationToken);
            return previous;
        }

        RecurringExpenseOccurrence? recurringOccurrence = null;
        RecurringExpenseSchedule? recurringSchedule = null;
        if (request.RecurringOccurrenceId is { } occurrenceId)
        {
            if (request.IdempotencyKey != occurrenceId) throw new DomainException("La clave de idempotencia debe coincidir con el vencimiento recurrente.");
            recurringOccurrence = await db.RecurringExpenseOccurrences.FromSqlInterpolated($"SELECT * FROM RecurringExpenseOccurrences WHERE TenantId = {tenantId} AND Id = {occurrenceId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("El vencimiento recurrente ya no está disponible.");
            recurringSchedule = await db.RecurringExpenseSchedules.FromSqlInterpolated($"SELECT * FROM RecurringExpenseSchedules WHERE TenantId = {tenantId} AND Id = {recurringOccurrence.ScheduleId} FOR UPDATE").SingleAsync(cancellationToken);
            if (!recurringOccurrence.IsPending || recurringSchedule.NextDueOn != recurringOccurrence.DueOn ||
                request.Description?.Trim() != recurringSchedule.Description || request.SupplierId != recurringSchedule.SupplierId ||
                request.TaxProfileId != recurringSchedule.TaxProfileId || request.Subtotal != recurringSchedule.Subtotal ||
                request.ExpenseAccountId != recurringSchedule.ExpenseAccountId || request.PaymentMethodId != recurringSchedule.PaymentMethodId ||
                request.CostCenterId != recurringSchedule.CostCenterId)
                throw new DomainException("Los datos del pago no coinciden con el vencimiento recurrente. Actualiza la programación y vuelve a prepararlo.");
        }

        var supplier = request.SupplierId is { } supplierId
            ? await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El proveedor no existe o está inactivo en esta empresa.")
            : null;
        var expenseAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == request.ExpenseAccountId && x.IsActive && x.Type == AccountType.Expense, cancellationToken)
            ?? throw new DomainException("Selecciona una cuenta de gasto activa.");
        var paymentMethod = await db.TenantPaymentMethods.SingleOrDefaultAsync(x => x.Id == request.PaymentMethodId && x.IsActive, cancellationToken)
            ?? throw new DomainException("El medio de pago no existe o está inactivo.");
        if (paymentMethod.LedgerAccountId is not { } paymentAccountId)
            throw new DomainException("Configura la cuenta contable del medio de pago antes de registrar gastos.");
        var paymentAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Id == paymentAccountId && x.IsActive && x.Type == AccountType.Asset && x.Code.StartsWith("10"), cancellationToken)
            ?? throw new DomainException("La cuenta del medio de pago debe ser una cuenta activa de efectivo o banco.");
        var taxRate = 0m;
        if (request.TaxProfileId is { } taxProfileId)
        {
            var taxProfile = await db.TaxProfiles.SingleOrDefaultAsync(x => x.Id == taxProfileId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El perfil de impuesto no existe o está inactivo.");
            taxRate = taxProfile.Rate;
        }
        var costCenter = request.CostCenterId is { } costCenterId
            ? await db.CostCenters.SingleOrDefaultAsync(x => x.Id == costCenterId && x.IsActive, cancellationToken)
                ?? throw new DomainException("El centro de costo no existe o está inactivo.")
            : null;

        ExpenseApprovalRequest? approvalRequest = null;
        if (request.ApprovalRequestId is { } approvalId)
        {
            approvalRequest = await db.ExpenseApprovalRequests.FromSqlInterpolated($"SELECT * FROM ExpenseApprovalRequests WHERE TenantId = {tenantId} AND Id = {approvalId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("La solicitud de aprobación no existe en esta empresa.");
            if (approvalRequest.Status != ExpenseApprovalStatus.Approved || approvalRequest.ExpenseId is not null ||
                approvalRequest.IssuedOn != request.IssuedOn || approvalRequest.Description != request.Description?.Trim() ||
                approvalRequest.SupplierId != request.SupplierId || approvalRequest.SupplierName != supplier?.Name || approvalRequest.SupplierDocumentNumber != request.SupplierDocumentNumber?.Trim() ||
                approvalRequest.TaxProfileId != request.TaxProfileId || approvalRequest.TaxRate != taxRate || approvalRequest.Subtotal != request.Subtotal ||
                approvalRequest.ExpenseAccountId != request.ExpenseAccountId || approvalRequest.ExpenseAccountCode != expenseAccount.Code || approvalRequest.ExpenseAccountName != expenseAccount.Name ||
                approvalRequest.CostCenterId != request.CostCenterId || approvalRequest.CostCenterCode != costCenter?.Code || approvalRequest.CostCenterName != costCenter?.Name)
                throw new DomainException("Los datos no coinciden con una solicitud aprobada y pendiente de pago. Actualiza la solicitud antes de continuar.");
        }

        CashSession? cashSession = null;
        PosRegister? register = null;
        if (paymentMethod.Type == PaymentMethodType.Cash)
        {
            if (string.IsNullOrWhiteSpace(request.RegisterCode)) throw new DomainException("Selecciona el terminal abierto para asociar el gasto en efectivo a su arqueo.");
            register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE TenantId = {tenantId} AND Code = {request.RegisterCode} AND IsActive = 1 FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("El terminal no existe o está inactivo.");
            await PosRegisterAccess.EnsureUserCanUseAsync(db, tenantId, register.Id, userId, cancellationToken);
            cashSession = await db.CashSessions.FromSqlInterpolated($"SELECT * FROM CashSessions WHERE TenantId = {tenantId} AND RegisterCode = {register.Code} AND Status = {(int)CashSessionStatus.Open} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken) ?? throw new DomainException("Abre el turno del terminal seleccionado antes de registrar gastos en efectivo.");
        }
        else if (!string.IsNullOrWhiteSpace(request.RegisterCode))
            throw new DomainException("Un gasto pagado por banco u otro medio no debe asociarse a un turno de efectivo.");

        var expenseCount = await db.Expenses.CountAsync(x => x.IssuedOn == issuedOn, cancellationToken);
        var number = $"G-{issuedOn:yyyyMMdd}-{expenseCount + 1:00000}";
        var cashNumber = register?.NextCashExpenseNumber();
        var expense = new Expense(tenantId, number, request.IdempotencyKey, actorId, issuedOn,
            request.Description, supplier?.Id, supplier?.Name, request.SupplierDocumentNumber,
            request.TaxProfileId, taxRate, request.Subtotal, expenseAccount, paymentMethod,
            paymentAccount, cashSession?.Id, register?.Code, cashNumber, costCenter?.Id, costCenter?.Code, costCenter?.Name,
            approvalRequest?.Id);
        var lines = new List<JournalEntryLine>
        {
            new(tenantId, expenseAccount.Id, expenseAccount.Code, expenseAccount.Name, expense.Subtotal, 0m, expense.Description, costCenter?.Id, costCenter?.Code, costCenter?.Name)
        };
        if (expense.TaxAmount > 0m)
        {
            var taxAccount = await db.ChartAccounts.SingleOrDefaultAsync(x => x.Code == "1300" && x.IsActive && x.Type == AccountType.Asset, cancellationToken)
                ?? throw new DomainException("Activa la cuenta contable 1300 · Impuestos acreditables para registrar el impuesto del gasto.");
            lines.Add(new JournalEntryLine(tenantId, taxAccount.Id, taxAccount.Code, taxAccount.Name, expense.TaxAmount, 0m,
                $"Impuesto acreditable · {expense.Number}", costCenter?.Id, costCenter?.Code, costCenter?.Name));
        }
        lines.Add(new JournalEntryLine(tenantId, paymentAccount.Id, paymentAccount.Code, paymentAccount.Name, 0m, expense.Total,
            $"Pago del gasto · {expense.Number}", costCenter?.Id, costCenter?.Code, costCenter?.Name));
        var entryNumber = $"GE-{issuedOn:yyyyMMdd}-{expense.Id:N}"[..35];
        db.Expenses.Add(expense);
        db.JournalEntries.Add(new JournalEntry(tenantId, entryNumber, issuedOn, $"Gasto · {expense.Number}", actorId, lines, "EXPENSE", expense.Id));
        if (recurringOccurrence is not null && recurringSchedule is not null)
        {
            recurringOccurrence.Resolve("paid", expense.Id);
            recurringSchedule.Advance();
        }
        approvalRequest?.MarkPaid(expense.Id);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return expense;
    }

    private static void EnsureSameExpense(Expense expense, CreateExpenseRequest request, Guid actorId)
    {
        if (expense.CreatedByUserId != actorId || expense.IssuedOn != request.IssuedOn || expense.Description != request.Description?.Trim() ||
            expense.SupplierId != request.SupplierId || expense.SupplierDocumentNumber != request.SupplierDocumentNumber?.Trim() ||
            expense.TaxProfileId != request.TaxProfileId || expense.Subtotal != request.Subtotal ||
            expense.ExpenseAccountId != request.ExpenseAccountId || expense.PaymentMethodId != request.PaymentMethodId ||
            expense.CostCenterId != request.CostCenterId ||
            expense.ApprovalRequestId != request.ApprovalRequestId ||
            expense.RegisterCode != request.RegisterCode?.Trim().ToUpperInvariant())
            throw new DomainException("La clave de idempotencia del gasto ya se usó con otros datos.");
    }

    private async Task<(Guid TenantId, Guid UserId)> EnsureAccessAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var userId = tenantContext.CurrentUserId ?? throw new TenantAccessException("Inicia sesión para registrar gastos.");
        await tenantAccess.EnsureCanOperateAsync(tenantId, userId, ct);
        return (tenantId, userId);
    }

    private async Task<StoreDbContext> CreateDbContextAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var db = await contextFactory.CreateDbContextAsync(ct);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = userId;
        return db;
    }
}
