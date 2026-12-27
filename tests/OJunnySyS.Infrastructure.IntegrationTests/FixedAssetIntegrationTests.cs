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
        await Assert.ThrowsExactlyAsync<DomainException>(() => firstRepository.CreateAsync(
            Request("INVALID-SCHEDULE") with { AcquiredOn = new DateOnly(9999, 12, 1), UsefulLifeMonths = 2 }));
        Assert.AreEqual(0, (await firstRepository.SearchAsync("INVALID-SCHEDULE")).Count,
            "No debe persistirse un activo que no pueda producir su calendario de depreciación.");
        Assert.AreEqual(1, (await firstRepository.SearchAsync("EQ-1")).Count);
        Assert.AreEqual(0, (await secondRepository.SearchAsync("EQ-1")).Count);

        await Assert.ThrowsExactlyAsync<DomainException>(() => firstRepository.CreateAsync(Request("eq-1")));
        var sameCodeInOtherTenant = await secondRepository.CreateAsync(Request("eq-1"));
        Assert.AreNotEqual(created.Id, sameCodeInOtherTenant.Id);

        await using (var seed = new StoreDbContext(options) { CurrentTenantId = firstTenant.Id })
        {
            seed.FixedAssets.AddRange(Enumerable.Range(2, 250).Select(index =>
                new OJunnySyS.Domain.Accounting.FixedAsset(firstTenant.Id, $"EQ-{index}", "Equipo de prueba",
                    "Equipo", new DateOnly(2026, 2, 1), 1000m, 100m, 12, "Oficina")));
            await seed.SaveChangesAsync();
        }

        Assert.AreEqual(250, (await firstRepository.SearchAsync("EQ-")).Count,
            "La lista conserva su límite de presentación.");
        var firstSummary = await firstRepository.GetSummaryAsync("EQ-");
        Assert.AreEqual(251, firstSummary.RegisteredCount,
            "El resumen debe incluir todos los resultados del tenant aunque la lista limite su página.");
        Assert.AreEqual(251, firstSummary.ActiveCount);
        Assert.AreEqual(251000m, firstSummary.ActiveAcquisitionCost);
        var secondSummary = await secondRepository.GetSummaryAsync("EQ-");
        Assert.AreEqual(1, secondSummary.RegisteredCount,
            "El resumen debe respetar el tenant activo.");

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
