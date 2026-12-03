using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class RecurringExpenseIntegrationTests
{
    [TestMethod]
    public async Task Approved_expense_is_paid_once_and_updates_approval_with_balanced_entry()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var today = new DateOnly(2026, 12, 2);
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa aprobaciones " + suffix, "expense-approval-" + suffix, "expense-approval-" + suffix + "@example.test", "America/Santo_Domingo");
        ApplicationUser NewUser(string role) { var email = $"expense-{role}-{suffix}@example.test"; return new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = role, UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() }; }
        var requester = NewUser("requester"); var approver = NewUser("approver");
        var expenseAccount = new ChartAccount(tenant.Id, "6010", "Servicios", AccountType.Expense);
        var bank = new ChartAccount(tenant.Id, "1010", "Banco operativo", AccountType.Asset);
        var method = new TenantPaymentMethod(tenant.Id, "transfer", "Transferencia", PaymentMethodType.Transfer, ledgerAccountId: bank.Id);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync(); db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant); db.Users.AddRange(requester, approver); db.ChartAccounts.AddRange(expenseAccount, bank); db.TenantPaymentMethods.Add(method);
            await db.SaveChangesAsync();
        }
        var factory = new TestContextFactory(options);
        var clock = new TestClock(today);
        var guard = new TenantAccessGuard(factory, clock);
        var approvalRepository = new EfExpenseApprovalRepository(factory, new TestTenantContext(tenant.Id, requester.Id), guard);
        var receiptBytes = "%PDF-1.7 recibo"u8.ToArray();
        var request = await approvalRepository.CreateAsync(new CreateExpenseApprovalRequest(today, "Servicio de internet", null, null,
            null, 1200m, expenseAccount.Id, null, "Servicio mensual",
            new CreateExpenseApprovalAttachmentRequest("recibo.pdf", "application/pdf", receiptBytes)), requester.Id);
        Assert.AreEqual(ExpenseApprovalStatus.PendingApproval, request.Status);
        var evidence = request.Attachments!.Single();
        var downloaded = await approvalRepository.GetAttachmentAsync(request.Id, evidence.Id);
        CollectionAssert.AreEqual(receiptBytes, downloaded.Content);
        var duplicate = await approvalRepository.AddAttachmentAsync(request.Id,
            new CreateExpenseApprovalAttachmentRequest("copia.pdf", "application/pdf", receiptBytes), requester.Id);
        Assert.AreEqual(evidence.Id, duplicate.Id);
        var otherTenant = new Tenant("Empresa sin acceso " + suffix, "expense-approval-other-" + suffix, "expense-approval-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherEmail = "expense-other-user-" + suffix + "@example.test";
        var otherUser = new ApplicationUser { Id = Guid.NewGuid(), TenantId = otherTenant.Id, DisplayName = "Otra empresa", UserName = otherEmail, NormalizedUserName = otherEmail.ToUpperInvariant(), Email = otherEmail, NormalizedEmail = otherEmail.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        await using (var db = new StoreDbContext(options) { CurrentTenantId = otherTenant.Id })
        { db.Tenants.Add(otherTenant); db.Users.Add(otherUser); await db.SaveChangesAsync(); }
        var otherRepository = new EfExpenseApprovalRepository(factory, new TestTenantContext(otherTenant.Id, otherUser.Id), guard);
        await Assert.ThrowsAsync<DomainException>(() => otherRepository.GetAttachmentAsync(request.Id, evidence.Id),
            "Una empresa distinta no debe descargar el comprobante.");

        var approverContext = new TestTenantContext(tenant.Id, approver.Id);
        var approverRepository = new EfExpenseApprovalRepository(factory, approverContext, guard);
        var approved = await approverRepository.ApproveAsync(request.Id, approver.Id,
            new DecideExpenseApprovalRequest("Validado", request.Revision), clock.UtcNow);
        Assert.AreEqual(ExpenseApprovalStatus.Approved, approved.Status);
        Assert.AreEqual(0, await CountAsync<JournalEntry>(options, tenant.Id), "Aprobar no debe crear asientos ni mover dinero.");

        var expenseRepository = new EfExpenseRepository(factory, approverContext, guard);
        var payment = new CreateExpenseRequest(Guid.NewGuid(), today, request.Description, request.SupplierId,
            request.SupplierDocumentNumber, request.TaxProfileId, request.Subtotal, request.ExpenseAccountId,
            method.Id, null, request.CostCenterId, ApprovalRequestId: request.Id);
        var posted = await expenseRepository.CreateAsync(payment, approver.Id, today);
        var replay = await expenseRepository.CreateAsync(payment, approver.Id, today);
        Assert.AreEqual(posted.Id, replay.Id);
        Assert.AreEqual(request.Id, posted.ApprovalRequestId);
        Assert.AreEqual(ExpenseApprovalStatus.Paid, (await approvalRepository.GetRecentAsync(100)).Single().Status);
        Assert.AreEqual(1, await CountAsync<Expense>(options, tenant.Id));
        Assert.AreEqual(1, await CountAsync<JournalEntry>(options, tenant.Id));
        await Assert.ThrowsAsync<DomainException>(() => expenseRepository.CreateAsync(payment with { IdempotencyKey = Guid.NewGuid() }, approver.Id, today),
            "Una solicitud aprobada solo puede pagarse una vez.");
    }

    [TestMethod]
    public async Task Due_payment_is_tenant_scoped_and_advances_once_with_its_expense_and_journal()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var today = new DateOnly(2026, 12, 2);
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa recurrentes " + suffix, "recurring-" + suffix, "recurring-" + suffix + "@example.test", "America/Santo_Domingo");
        var email = "recurring-user-" + suffix + "@example.test";
        var user = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador", UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var expenseAccount = new ChartAccount(tenant.Id, "6000", "Gastos recurrentes", AccountType.Expense);
        var bank = new ChartAccount(tenant.Id, "1010", "Banco operativo", AccountType.Asset);
        var method = new TenantPaymentMethod(tenant.Id, "transfer", "Transferencia", PaymentMethodType.Transfer, ledgerAccountId: bank.Id);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant); db.Users.Add(user); db.ChartAccounts.AddRange(expenseAccount, bank); db.TenantPaymentMethods.Add(method);
            await db.SaveChangesAsync();
        }
        var factory = new TestContextFactory(options);
        var tenantContext = new TestTenantContext(tenant.Id, user.Id);
        var clock = new TestClock(today);
        var guard = new TenantAccessGuard(factory, clock);
        var schedules = new EfRecurringExpenseRepository(factory, tenantContext, guard);
        var request = new CreateRecurringExpenseRequest("Internet de oficina", "Servicio de internet", null, null,
            1500m, expenseAccount.Id, method.Id, null, ExpenseRecurrence.Monthly, today, null);
        var schedule = await schedules.CreateAsync(request);
        var due = (await schedules.PrepareDueAsync(today)).Single();
        Assert.IsTrue(due.IsPending);
        Assert.AreEqual(schedule.Id, due.ScheduleId);
        Assert.AreEqual(due.Id, (await schedules.PrepareDueAsync(today)).Single().Id, "Preparar varias veces no duplica el mismo vencimiento.");
        await Assert.ThrowsAsync<DomainException>(() => schedules.UpdateAsync(schedule.Id, request with { Subtotal = 1600m }, schedule.Revision),
            "No se debe editar una programación mientras su vencimiento está pendiente.");

        var expenses = new EfExpenseRepository(factory, tenantContext, guard);
        Assert.IsNull(due.SupplierId);
        var expenseRequest = new CreateExpenseRequest(due.Id, today, due.Description, due.SupplierId, null,
            due.TaxProfileId, due.Subtotal, due.ExpenseAccountId, due.PaymentMethodId, null, due.CostCenterId, due.Id);
        var posted = await expenses.CreateAsync(expenseRequest, user.Id, today);
        var replay = await expenses.CreateAsync(expenseRequest, user.Id, today);
        Assert.AreEqual(posted.Id, replay.Id);
        Assert.AreEqual(1, await CountAsync<Expense>(options, tenant.Id));
        Assert.AreEqual(1, await CountAsync<JournalEntry>(options, tenant.Id));
        var occurrence = (await schedules.GetOccurrencesAsync()).Single();
        Assert.IsFalse(occurrence.IsPending);
        Assert.AreEqual("paid", occurrence.Resolution);
        Assert.AreEqual(posted.Id, occurrence.ExpenseId);
        var advanced = (await schedules.GetSchedulesAsync()).Single();
        Assert.AreEqual(today.AddMonths(1), advanced.NextDueOn);
        var updated = await schedules.UpdateAsync(schedule.Id, request with { Name = "Internet actualizado", Subtotal = 1600m }, advanced.Revision);
        Assert.AreEqual(advanced.Revision + 1, updated.Revision);
        Assert.AreEqual("Internet actualizado", updated.Name);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => schedules.UpdateAsync(schedule.Id, request, advanced.Revision),
            "Una edición con revisión antigua debe ser rechazada.");
    }

    private static async Task<int> CountAsync<TEntity>(DbContextOptions<StoreDbContext> options, Guid tenantId) where TEntity : class
    { await using var db = new StoreDbContext(options) { CurrentTenantId = tenantId }; return await db.Set<TEntity>().CountAsync(); }

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    { public StoreDbContext CreateDbContext() => new(options); public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext()); }
    private sealed class TestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    { public Guid? CurrentTenantId { get; private set; } = tenantId; public Guid? CurrentUserId { get; private set; } = userId; public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta la empresa."); public void SetTenantId(Guid? value) => CurrentTenantId = value; }
    private sealed class TestClock(DateOnly today) : IBusinessClock
    {
        public DateTimeOffset UtcNow => today.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(today, today);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) => (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
