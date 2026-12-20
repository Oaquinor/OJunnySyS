using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class AccountingPeriodPostingGuardTests
{
    [TestMethod]
    public async Task Closed_period_blocks_all_journal_writes_but_open_periods_still_post()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Cierre contable " + suffix, "accounting-close-" + suffix,
            "accounting-close-" + suffix + "@example.test", "America/Santo_Domingo");
        var actorId = Guid.NewGuid();
        var user = new ApplicationUser
        {
            Id = actorId, TenantId = tenant.Id, DisplayName = "Contabilidad",
            UserName = "accounting-close-user-" + suffix + "@example.test",
            NormalizedUserName = ("accounting-close-user-" + suffix + "@example.test").ToUpperInvariant(),
            Email = "accounting-close-user-" + suffix + "@example.test",
            NormalizedEmail = ("accounting-close-user-" + suffix + "@example.test").ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var expense = new ChartAccount(tenant.Id, "6000", "Gastos operativos", AccountType.Expense);
        var cash = new ChartAccount(tenant.Id, "1000", "Caja", AccountType.Asset, isSystem: true);
        var closedPeriod = new AccountingPeriodControl(tenant.Id, new DateOnly(2026, 11, 1), actorId,
            "Cierre mensual validado por contabilidad", DateTimeOffset.UtcNow);

        await using (var setup = new StoreDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.CurrentTenantId = tenant.Id;
            setup.Tenants.Add(tenant); setup.Users.Add(user);
            setup.ChartAccounts.AddRange(expense, cash);
            setup.AccountingPeriodControls.Add(closedPeriod);
            await setup.SaveChangesAsync();
        }

        await using (var closedDb = new StoreDbContext(options) { CurrentTenantId = tenant.Id, CurrentUserId = actorId })
        {
            closedDb.JournalEntries.Add(CreateEntry(tenant.Id, actorId, expense, cash, new DateOnly(2026, 11, 30), "CERRADO"));
            await Assert.ThrowsExactlyAsync<DomainException>(() => closedDb.SaveChangesAsync());
        }

        await using (var openDb = new StoreDbContext(options) { CurrentTenantId = tenant.Id, CurrentUserId = actorId })
        {
            openDb.JournalEntries.Add(CreateEntry(tenant.Id, actorId, expense, cash, new DateOnly(2026, 12, 1), "ABIERTO"));
            await openDb.SaveChangesAsync();
        }

        await using var verify = new StoreDbContext(options);
        Assert.AreEqual(0, await verify.JournalEntries.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenant.Id && x.Number == "CERRADO"));
        Assert.AreEqual(1, await verify.JournalEntries.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenant.Id && x.Number == "ABIERTO"));
    }

    [TestMethod]
    public async Task Month_close_uses_local_midnight_and_supersedes_an_older_repeatable_read_snapshot()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Requiere MySQL aislado.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Frontera QA", "period-" + suffix, suffix + "@example.test", "America/Santo_Domingo");
        var scope = new PeriodScope(tenant.Id, Guid.NewGuid());
        var actor = scope.CurrentUserId!.Value;
        var factory = new PeriodFactory(options, scope);
        var cash = new ChartAccount(tenant.Id, "1000", "Caja", AccountType.Asset, isSystem: true);
        var expense = new ChartAccount(tenant.Id, "6000", "Gastos", AccountType.Expense);
        await using (var seed = factory.CreateDbContext())
        {
            await seed.Database.MigrateAsync();
            seed.Tenants.Add(tenant);
            seed.Users.Add(new ApplicationUser
            {
                Id = actor, TenantId = tenant.Id, DisplayName = "Contabilidad",
                UserName = suffix, Email = suffix + "@example.test", SecurityStamp = suffix, ConcurrencyStamp = suffix
            });
            seed.ChartAccounts.AddRange(cash, expense);
            await seed.SaveChangesAsync();
        }

        var clock = new PeriodClock { UtcNow = new DateTimeOffset(2027, 1, 1, 3, 59, 59, TimeSpan.Zero) };
        var service = new AccountingPeriodService(new EfAccountingPeriodRepository(factory, scope), scope, clock);
        var month = new DateOnly(2026, 12, 1);
        const string reason = "Cierre de período de prueba";
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.CloseAsync(month, new(reason)));

        await using var pending = factory.CreateDbContext();
        await using var tx = await pending.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        Assert.IsFalse(await pending.AccountingPeriodControls.AnyAsync());
        clock.UtcNow = clock.UtcNow.AddSeconds(1);
        await service.CloseAsync(month, new(reason));
        pending.JournalEntries.Add(CreateEntry(tenant.Id, actor, expense, cash, month.AddDays(30), "TARDIO"));
        var error = await Assert.ThrowsExactlyAsync<DomainException>(() => pending.SaveChangesAsync());
        StringAssert.Contains(error.Message, "cerrado");
        await tx.RollbackAsync();
    }

    private sealed class PeriodScope(Guid tenant, Guid user) : ITenantContext
    {
        public Guid? CurrentTenantId => tenant;
        public Guid? CurrentUserId => user;
        public Guid GetRequiredTenantId() => tenant;
        public void SetTenantId(Guid? tenantId) => throw new NotSupportedException();
    }

    private sealed class PeriodFactory(DbContextOptions<StoreDbContext> options, PeriodScope scope) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options)
        {
            CurrentTenantId = scope.CurrentTenantId, CurrentUserId = scope.CurrentUserId
        };
    }

    private sealed class PeriodClock : IBusinessClock
    {
        private readonly SystemBusinessClock clock = new("America/Santo_Domingo");
        public DateTimeOffset UtcNow { get; set; }
        public DateTimeOffset ToBusinessTime(DateTimeOffset t) => clock.ToBusinessTime(t);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => throw new NotSupportedException();
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly a, DateOnly b) => clock.GetUtcRange(a, b);
    }

    private static JournalEntry CreateEntry(Guid tenantId, Guid actorId, ChartAccount expense, ChartAccount cash,
        DateOnly date, string number) => new(tenantId, number, date, "Prueba de período contable", actorId,
        [new JournalEntryLine(tenantId, expense.Id, expense.Code, expense.Name, 100m, 0m),
         new JournalEntryLine(tenantId, cash.Id, cash.Code, cash.Name, 0m, 100m)]);
}
