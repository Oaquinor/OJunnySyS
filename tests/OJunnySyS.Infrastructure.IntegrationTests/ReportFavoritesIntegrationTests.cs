using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Reporting;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class ReportFavoritesIntegrationTests
{
    [TestMethod]
    public async Task Favorites_persist_per_user_and_tenant_and_toggle_idempotently()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa favoritos " + suffix, "report-favorites-" + suffix, "favorites-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa favoritos " + suffix, "report-favorites-other-" + suffix, "favorites-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var firstUser = CreateUser(tenant.Id, "favorite-first-" + suffix + "@example.test");
        var secondUser = CreateUser(tenant.Id, "favorite-second-" + suffix + "@example.test");
        var privateUser = CreateUser(otherTenant.Id, "favorite-private-" + suffix + "@example.test");
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, otherTenant);
            db.Users.AddRange(firstUser, secondUser, privateUser);
            await db.SaveChangesAsync();
        }

        var clock = new FavoriteTestClock();
        var tenantContext = new FavoriteTestTenantContext(tenant.Id, firstUser.Id);
        var factory = new FavoriteTestContextFactory(options);
        var repository = new EfReportFavoriteRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));

        await repository.SetAsync(ReportFavoriteKeys.Sales, true);
        await repository.SetAsync(ReportFavoriteKeys.Sales, true);
        Assert.AreEqual(1, (await repository.GetAsync()).Count, "Repetir la acción no duplica el favorito.");

        tenantContext.SetUserId(secondUser.Id);
        Assert.AreEqual(0, (await repository.GetAsync()).Count, "Los favoritos de otro usuario no aparecen en esta sesión.");
        await repository.SetAsync(ReportFavoriteKeys.CashFlow, true);
        Assert.AreEqual(ReportFavoriteKeys.CashFlow, (await repository.GetAsync()).Single().ReportKey);

        tenantContext.SetTenantId(otherTenant.Id);
        tenantContext.SetUserId(privateUser.Id);
        Assert.AreEqual(0, (await repository.GetAsync()).Count, "Los favoritos no se filtran desde otra empresa.");

        tenantContext.SetTenantId(tenant.Id);
        tenantContext.SetUserId(firstUser.Id);
        await repository.SetAsync(ReportFavoriteKeys.Sales, false);
        Assert.AreEqual(0, (await repository.GetAsync()).Count);
    }

    private static ApplicationUser CreateUser(Guid tenantId, string email) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = "Usuario reportes",
        UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email,
        NormalizedEmail = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(),
        ConcurrencyStamp = Guid.NewGuid().ToString()
    };

    private sealed class FavoriteTestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class FavoriteTestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; private set; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa de prueba.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
        public void SetUserId(Guid? value) => CurrentUserId = value;
    }

    private sealed class FavoriteTestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
