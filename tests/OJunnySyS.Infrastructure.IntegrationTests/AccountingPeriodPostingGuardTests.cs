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

    private static JournalEntry CreateEntry(Guid tenantId, Guid actorId, ChartAccount expense, ChartAccount cash,
        DateOnly date, string number) => new(tenantId, number, date, "Prueba de período contable", actorId,
        [new JournalEntryLine(tenantId, expense.Id, expense.Code, expense.Name, 100m, 0m),
         new JournalEntryLine(tenantId, cash.Id, cash.Code, cash.Name, 0m, 100m)]);
}
