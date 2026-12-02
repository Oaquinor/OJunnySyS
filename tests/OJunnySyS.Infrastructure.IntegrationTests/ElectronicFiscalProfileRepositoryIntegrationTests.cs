using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class ElectronicFiscalProfileRepositoryIntegrationTests
{
    [TestMethod]
    public async Task Fiscal_profile_is_tenant_scoped_and_revision_protected()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa fiscal " + suffix, "fiscal-" + suffix, "fiscal-" + suffix + "@example.test", "America/Santo_Domingo");
        var email = "fiscal-user-" + suffix + "@example.test";
        var user = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Admin", UserName = email,
            NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.Add(tenant);
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        var factory = new TestContextFactory(options);
        var clock = new TestClock();
        var repository = new EfElectronicFiscalProfileRepository(factory, new TestTenantContext(tenant.Id, user.Id),
            new TenantAccessGuard(factory, clock));
        var expiresAt = DateTimeOffset.UtcNow.AddMonths(6);
        var created = await repository.SaveAsync(DgiiEnvironment.Test, "protected-pfx", "protected-password", "A1B2C3",
            expiresAt, false, expectedRevision: 0);
        Assert.AreEqual(1, created.Revision);
        Assert.AreEqual("protected-pfx", (await repository.GetAsync())!.EncryptedCertificate);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repository.SaveAsync(DgiiEnvironment.Production,
            "changed", "changed", "D4E5F6", expiresAt, true, expectedRevision: 0));
    }

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(new StoreDbContext(options));
    }

    private sealed class TestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Missing tenant.");
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }

    private sealed class TestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateOnly Today => DateOnly.FromDateTime(UtcNow.UtcDateTime);
        public DateTimeOffset ToBusinessTime(DateTimeOffset utc) => utc;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(Today, Today);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly startInclusive, DateOnly endInclusive) =>
            (new DateTimeOffset(startInclusive.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                new DateTimeOffset(endInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    }
}
