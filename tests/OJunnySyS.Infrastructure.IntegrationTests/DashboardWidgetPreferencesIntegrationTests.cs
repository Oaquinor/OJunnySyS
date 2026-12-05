using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Reporting;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class DashboardWidgetPreferencesIntegrationTests
{
    [TestMethod]
    public async Task Layout_persists_order_and_visibility_per_user_and_tenant_and_can_reset()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa tablero " + suffix, "dashboard-layout-" + suffix, "dashboard-layout-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa tablero " + suffix, "dashboard-layout-other-" + suffix, "dashboard-layout-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var firstUser = CreateUser(tenant.Id, "dashboard-first-" + suffix + "@example.test");
        var secondUser = CreateUser(tenant.Id, "dashboard-second-" + suffix + "@example.test");
        var privateUser = CreateUser(otherTenant.Id, "dashboard-private-" + suffix + "@example.test");
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, otherTenant);
            db.Users.AddRange(firstUser, secondUser, privateUser);
            await db.SaveChangesAsync();
        }

        var clock = new DashboardTestClock();
        var tenantContext = new DashboardTestTenantContext(tenant.Id, firstUser.Id);
        var factory = new DashboardTestContextFactory(options);
        var repository = new EfDashboardWidgetPreferenceRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));
        var reorderedKeys = new[] { DashboardWidgetKeys.PeriodSummary, DashboardWidgetKeys.TodayOperations,
            DashboardWidgetKeys.DailySales, DashboardWidgetKeys.RecentActivity };
        var layout = reorderedKeys.Select((key, index) => new DashboardWidgetPreferenceSetting(key, index + 1, key != DashboardWidgetKeys.DailySales)).ToArray();
        await repository.SaveAsync(layout);

        var firstUserLayout = await repository.GetAsync();
        Assert.AreEqual(4, firstUserLayout.Count);
        Assert.AreEqual(DashboardWidgetKeys.PeriodSummary, firstUserLayout[0].WidgetKey);
        Assert.IsFalse(firstUserLayout.Single(x => x.WidgetKey == DashboardWidgetKeys.DailySales).IsVisible);
        Assert.IsTrue(firstUserLayout.Single(x => x.WidgetKey == DashboardWidgetKeys.TodayOperations).IsVisible);
        Assert.AreEqual(2, firstUserLayout.Single(x => x.WidgetKey == DashboardWidgetKeys.TodayOperations).SortOrder);

        tenantContext.SetUserId(secondUser.Id);
        Assert.AreEqual(0, (await repository.GetAsync()).Count, "Otro usuario de la misma empresa comienza con su propio diseño predeterminado.");
        var secondUserLayout = DashboardWidgetKeys.All.Reverse().Select((key, index) => new DashboardWidgetPreferenceSetting(key, index + 1, true)).ToArray();
        await repository.SaveAsync(secondUserLayout);
        Assert.AreEqual(DashboardWidgetKeys.RecentActivity, (await repository.GetAsync()).First().WidgetKey);

        tenantContext.SetTenantId(otherTenant.Id);
        tenantContext.SetUserId(privateUser.Id);
        Assert.AreEqual(0, (await repository.GetAsync()).Count, "Las preferencias no se comparten entre empresas.");

        tenantContext.SetTenantId(tenant.Id);
        tenantContext.SetUserId(firstUser.Id);
        Assert.IsFalse((await repository.GetAsync()).Single(x => x.WidgetKey == DashboardWidgetKeys.DailySales).IsVisible);
        await repository.ResetAsync();
        Assert.AreEqual(0, (await repository.GetAsync()).Count, "Restaurar elimina únicamente las preferencias del usuario y empresa activos.");
    }

    private static ApplicationUser CreateUser(Guid tenantId, string email) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = "Usuario tablero",
        UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email,
        NormalizedEmail = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(),
        ConcurrencyStamp = Guid.NewGuid().ToString()
    };

    private sealed class DashboardTestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class DashboardTestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; private set; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa de prueba.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
        public void SetUserId(Guid? value) => CurrentUserId = value;
    }

    private sealed class DashboardTestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 5));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
