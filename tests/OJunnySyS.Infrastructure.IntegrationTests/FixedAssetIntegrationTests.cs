using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class FixedAssetIntegrationTests
{
    [TestMethod]
    public async Task Register_is_tenant_scoped_unique_per_tenant_and_does_not_post_journals()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");

        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var firstTenant = new Tenant("Activos " + suffix, "asset-" + suffix, "asset-" + suffix + "@example.test", "America/Santo_Domingo");
        var secondTenant = new Tenant("Activos otra " + suffix, "asset-other-" + suffix, "asset-other-" + suffix + "@example.test", "America/Santo_Domingo");

        await using (var setup = new StoreDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.Tenants.AddRange(firstTenant, secondTenant);
            await setup.SaveChangesAsync();
        }

        var factory = new TestContextFactory(options);
        var firstRepository = new EfFixedAssetRepository(factory, new TestTenantContext(firstTenant.Id));
        var secondRepository = new EfFixedAssetRepository(factory, new TestTenantContext(secondTenant.Id));
        long journalCountBefore;
        await using (var verify = new StoreDbContext(options) { CurrentTenantId = firstTenant.Id })
            journalCountBefore = await verify.JournalEntries.AsNoTracking().CountAsync();

        var created = await firstRepository.CreateAsync(Request("EQ-1"));
        Assert.AreNotEqual(Guid.Empty, created.Id);
        Assert.AreEqual(1, (await firstRepository.SearchAsync("EQ-1")).Count);
        Assert.AreEqual(0, (await secondRepository.SearchAsync("EQ-1")).Count);

        await Assert.ThrowsExactlyAsync<DomainException>(() => firstRepository.CreateAsync(Request("eq-1")));
        var sameCodeInOtherTenant = await secondRepository.CreateAsync(Request("eq-1"));
        Assert.AreNotEqual(created.Id, sameCodeInOtherTenant.Id);

        await using (var verify = new StoreDbContext(options) { CurrentTenantId = firstTenant.Id })
        {
            Assert.AreEqual(journalCountBefore, await verify.JournalEntries.AsNoTracking().CountAsync(),
                "Registrar/consultar un activo no debe generar asientos.");
        }
    }

    private static CreateFixedAssetRequest Request(string code) =>
        new(code, "Equipo de prueba", "Equipo", new DateOnly(2026, 2, 1), 1000m, 100m, 12, "Oficina", null);

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => null;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new InvalidOperationException("Falta empresa.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }
}
