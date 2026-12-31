using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class AttachmentRetentionArchiveIntegrationTests
{
    [TestMethod]
    public async Task ArchiveSource_IsTenantScopedAndContainsVerifiedPrivateContent()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa archivo " + suffix, "archive-" + suffix, "archive-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = NewUser(tenant.Id, "archive-user-" + suffix + "@example.test");
        var expenseAccount = new ChartAccount(tenant.Id, "6010", "Gastos de prueba", AccountType.Expense);
        var content = "%PDF-1.7 evidencia de archivo"u8.ToArray();

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant);
            db.Users.Add(user);
            db.ChartAccounts.Add(expenseAccount);
            await db.SaveChangesAsync();
        }

        var factory = new TestContextFactory(options);
        var clock = new SystemBusinessClock("America/Santo_Domingo");
        var guard = new TenantAccessGuard(factory, clock);
        var context = new TestTenantContext(tenant.Id, user.Id);
        var approvals = new EfExpenseApprovalRepository(factory, context, guard);
        var request = await approvals.CreateAsync(new CreateExpenseApprovalRequest(new DateOnly(2026, 5, 1),
            "Servicio de conservación", null, null, null, 100m, expenseAccount.Id, null, "Prueba", 
            new CreateExpenseApprovalAttachmentRequest("comprobante.pdf", "application/pdf", content)), user.Id);
        var attachmentId = request.Attachments!.Single().Id;
        var retention = new EfAttachmentRetentionRepository(factory, context, guard);

        var first = await retention.GetPageAsync(1, 1);
        Assert.AreEqual(1, first.TotalCount);
        var item = first.Items.Single();
        Assert.AreEqual(attachmentId, item.Id);
        Assert.AreEqual(RetentionAttachmentKind.ExpenseApproval, item.Kind);
        Assert.AreEqual(request.Number, item.ParentNumber);
        var next = await retention.GetPageAsync(2, 1);
        Assert.AreEqual(0, next.Items.Count);
        Assert.AreEqual(1, next.TotalCount);

        var source = await retention.GetArchiveSourceAsync(RetentionAttachmentKind.ExpenseApproval, attachmentId);
        Assert.AreEqual(request.Number, source.ParentNumber);
        CollectionAssert.AreEqual(content, source.Content);
        Assert.AreEqual(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(content)),
            source.Sha256.ToLowerInvariant());

        var audit = new EfAuditLogRepository(factory, context, guard);
        await audit.RecordPrivateAttachmentReadAsync(new PrivateAttachmentReadRequest(attachmentId,
            PrivateAttachmentKind.ExpenseApproval, "archive-export-test", IsArchiveExport: true));
        await using (var verifyAudit = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var auditEvent = await verifyAudit.TenantAuditEvents.AsNoTracking()
                .SingleAsync(x => x.EntityId == attachmentId && x.EventCode == "PrivateAttachmentArchiveExport");
            Assert.AreEqual(user.Id, auditEvent.ActorUserId);
            Assert.AreEqual("archive-export-test", auditEvent.CorrelationId);
            Assert.IsNull(auditEvent.ChangedValuesJson);
        }

        var otherTenant = new Tenant("Empresa externa " + suffix, "archive-other-" + suffix,
            "archive-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherUser = NewUser(otherTenant.Id, "archive-other-user-" + suffix + "@example.test");
        await using (var db = new StoreDbContext(options) { CurrentTenantId = otherTenant.Id })
        {
            db.Tenants.Add(otherTenant);
            db.Users.Add(otherUser);
            await db.SaveChangesAsync();
        }
        var otherRetention = new EfAttachmentRetentionRepository(factory,
            new TestTenantContext(otherTenant.Id, otherUser.Id), new TenantAccessGuard(factory, clock));
        var unrelatedPage = await otherRetention.GetPageAsync(1, 25);
        Assert.AreEqual(0, unrelatedPage.TotalCount);
        Assert.AreEqual(0, unrelatedPage.Items.Count);
        await Assert.ThrowsExactlyAsync<DomainException>(() =>
            otherRetention.GetArchiveSourceAsync(RetentionAttachmentKind.ExpenseApproval, attachmentId));
    }

    private static ApplicationUser NewUser(Guid tenantId, string email) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = "Operador", UserName = email,
        NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
        SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
    };

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class TestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; private set; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta la empresa.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }
}
