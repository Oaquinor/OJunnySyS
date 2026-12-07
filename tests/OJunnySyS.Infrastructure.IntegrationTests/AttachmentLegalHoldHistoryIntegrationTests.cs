using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class AttachmentLegalHoldHistoryIntegrationTests
{
    [TestMethod]
    public async Task LegalHoldHistory_IsAppendOnlyAndIsolatedByTenant()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var firstTenant = NewTenant("hold-first-" + suffix);
        var secondTenant = NewTenant("hold-second-" + suffix);
        var firstUser = NewUser(firstTenant.Id, "hold-first-" + suffix + "@example.test");
        var secondUser = NewUser(secondTenant.Id, "hold-second-" + suffix + "@example.test");
        var attachmentId = Guid.NewGuid();
        var firstContext = new TestTenantContext(firstTenant.Id, firstUser.Id);

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(firstTenant, secondTenant);
            db.Users.AddRange(firstUser, secondUser);
            await db.SaveChangesAsync();

            db.CurrentTenantId = firstTenant.Id;
            db.CurrentUserId = firstUser.Id;
            db.AttachmentLegalHoldEvents.Add(new(firstTenant.Id, "ExpenseApproval", attachmentId,
                "GAS-100", "recibo.pdf", new string('a', 64), true, "Auditoría iniciada", firstUser.Id,
                DateTimeOffset.UtcNow.AddMinutes(-1), 2));
            db.AttachmentLegalHoldEvents.Add(new(firstTenant.Id, "ExpenseApproval", attachmentId,
                "GAS-100", "recibo.pdf", new string('a', 64), false, "Auditoría concluida", firstUser.Id,
                DateTimeOffset.UtcNow, 3));
            await db.SaveChangesAsync();

            db.CurrentTenantId = secondTenant.Id;
            db.CurrentUserId = secondUser.Id;
            db.AttachmentLegalHoldEvents.Add(new(secondTenant.Id, "ExpenseApproval", attachmentId,
                "GAS-200", "recibo.pdf", new string('b', 64), true, "Revisión interna", secondUser.Id,
                DateTimeOffset.UtcNow, 2));
            await db.SaveChangesAsync();
        }

        await using (var immutableDb = new StoreDbContext(options)
        {
            CurrentTenantId = firstTenant.Id,
            CurrentUserId = firstUser.Id
        })
        {
            var eventToDelete = await immutableDb.AttachmentLegalHoldEvents.FirstAsync();
            immutableDb.AttachmentLegalHoldEvents.Remove(eventToDelete);
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => immutableDb.SaveChangesAsync());
        }

        var repository = new EfAttachmentRetentionRepository(new TestContextFactory(options), firstContext,
            new AllowTenantAccessForTest());
        var firstHistory = await repository.GetLegalHoldHistoryAsync(RetentionAttachmentKind.ExpenseApproval, attachmentId);
        Assert.AreEqual(2, firstHistory.Count);
        Assert.AreEqual("Auditoría concluida", firstHistory[0].Reason);
        Assert.AreEqual("Auditoría iniciada", firstHistory[1].Reason);
        Assert.AreEqual("Operador de conservación", firstHistory[0].ActorName);

        firstContext.SetTenantId(secondTenant.Id);
        firstContext.SetUserId(secondUser.Id);
        var secondHistory = await repository.GetLegalHoldHistoryAsync(RetentionAttachmentKind.ExpenseApproval, attachmentId);
        Assert.AreEqual(1, secondHistory.Count);
        Assert.AreEqual("GAS-200", secondHistory[0].ParentNumber);
        Assert.AreEqual("Revisión interna", secondHistory[0].Reason);
    }

    private static Tenant NewTenant(string suffix) => new("Empresa " + suffix, suffix,
        suffix + "@example.test", "America/Santo_Domingo");

    private static ApplicationUser NewUser(Guid tenantId, string email) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = "Operador de conservación", UserName = email,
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
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa de prueba.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
        public void SetUserId(Guid? value) => CurrentUserId = value;
    }

    private sealed class AllowTenantAccessForTest : ITenantAccessGuard
    {
        public Task EnsureCanOperateAsync(Guid tenantId, Guid? userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
