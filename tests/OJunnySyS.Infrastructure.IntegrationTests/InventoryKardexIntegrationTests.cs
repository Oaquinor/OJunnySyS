using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class InventoryKardexIntegrationTests
{
    [TestMethod]
    public async Task Kardex_UsesPersistedOpeningAndClosingBalancesAndScopesByTenant()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var tenant = new Tenant("Kardex " + suffix, "kardex-" + suffix, $"kardex-{suffix}@example.test", "America/Santo_Domingo");
        var other = new Tenant("Privado " + suffix, "private-kardex-" + suffix, $"private-kardex-{suffix}@example.test", "America/Santo_Domingo");
        var actor = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, UserName = $"kardex-{suffix}@example.test",
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Principal");
        var product = new Product(tenant.Id, "KX-" + suffix, "Producto Kardex", "Pruebas", 1m, 10);
        var otherWarehouse = new Warehouse(other.Id, "MAIN", "Privado");
        var otherProduct = new Product(other.Id, "KX-" + suffix, "Producto privado", "Pruebas", 1m, 99);
        var opening = new InventoryMovement(tenant.Id, product.Id, InventoryMovementType.StockAdjustment, 10m, 10m, "Saldo inicial", warehouse.Id);
        var during = new InventoryMovement(tenant.Id, product.Id, InventoryMovementType.PurchaseReceipt, 3m, 13m, "RC-KX", warehouse.Id, 2.3456m, 3m, 7.04m, Guid.NewGuid());
        var foreign = new InventoryMovement(other.Id, otherProduct.Id, InventoryMovementType.StockAdjustment, 99m, 99m, "Privado", otherWarehouse.Id);

        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, other);
            db.Users.Add(actor);
            db.Warehouses.Add(warehouse); db.Products.Add(product); db.InventoryMovements.AddRange(opening, during);
            db.Entry(opening).Property(x => x.CreatedAtUtc).CurrentValue = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
            db.Entry(during).Property(x => x.CreatedAtUtc).CurrentValue = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
            await db.SaveChangesAsync();
        }
        await using (var db = new StoreDbContext(options) { CurrentTenantId = other.Id })
        {
            var privateActor = new ApplicationUser { Id = Guid.NewGuid(), TenantId = other.Id, UserName = $"private-{suffix}@example.test",
                SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
            db.Users.Add(privateActor); db.Warehouses.Add(otherWarehouse); db.Products.Add(otherProduct); db.InventoryMovements.Add(foreign);
            await db.SaveChangesAsync();
        }

        var factory = new TestFactory(options);
        var context = new TestTenant(tenant.Id, actor.Id);
        var clock = new TestClock();
        var repository = new EfInventoryOperationsRepository(factory, context, new TestTenantGuard(), clock);
        var period = await repository.GetKardexPageAsync(product.Id, warehouse.Id, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10), 1, 50);
        Assert.AreEqual(10m, period.OpeningBalance);
        Assert.AreEqual(13m, period.ClosingBalance);
        Assert.AreEqual(1, period.TotalEntries);
        Assert.AreEqual(3m, period.Entries.Single().QuantityDelta);
        Assert.AreEqual(2.3456m, period.Entries.Single().UnitCostSnapshot);
        Assert.AreEqual(7.04m, period.KnownIncomingAmount);
        Assert.AreEqual(1, period.EvidencedEntries);
        var both = await repository.GetKardexPageAsync(product.Id, warehouse.Id, new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 10), 1, 1);
        Assert.AreEqual(2, both.TotalEntries); Assert.AreEqual(1, both.EvidencedEntries);
        Assert.AreEqual(13m, both.AbsoluteQuantity); Assert.AreEqual(3m, both.CostedQuantity);
        Assert.IsNull(both.Entries.Single().ValuationAmountSnapshot);
        Assert.AreEqual(7.04m, both.KnownIncomingAmount, "Totales del período, no solo de la página.");
        var second = await repository.GetKardexPageAsync(product.Id, warehouse.Id, new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 10), 2, 1);
        Assert.AreEqual(both.KnownIncomingAmount, second.KnownIncomingAmount);
        Assert.AreEqual(7.04m, second.Entries.Single().ValuationAmountSnapshot);
        var empty = await repository.GetKardexPageAsync(product.Id, warehouse.Id, new DateOnly(2026, 12, 11), new DateOnly(2026, 12, 11), 1, 50);
        Assert.AreEqual(0, empty.TotalEntries);
        Assert.AreEqual(13m, empty.OpeningBalance);
        Assert.AreEqual(13m, empty.ClosingBalance);
        await Assert.ThrowsAsync<OJunnySyS.Domain.Common.DomainException>(() =>
            repository.GetKardexPageAsync(otherProduct.Id, otherWarehouse.Id, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10), 1, 50));

        // Two tied groups. A page boundary crosses each one. The second group's net is zero.
        var tiedDay = new DateOnly(2026, 12, 12);
        var stamp = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            void Add(string reference, decimal from, decimal to, int secondOffset)
            {
                var movement = new InventoryMovement(tenant.Id, product.Id, InventoryMovementType.StockAdjustment,
                    to - from, to, reference, warehouse.Id);
                db.InventoryMovements.Add(movement);
                db.Entry(movement).Property(x => x.CreatedAtUtc).CurrentValue = stamp.AddSeconds(secondOffset);
            }
            Add("D", 11m, 10m, 1);
            Add("B", 9m, 10m, 0);
            Add("A", 13m, 9m, 0);
            Add("C", 10m, 11m, 1);
            await db.SaveChangesAsync();
        }
        for (int i = 0; i < 4; i++)
        {
            var slice = await repository.GetKardexPageAsync(product.Id, warehouse.Id, tiedDay, tiedDay, i + 1, 1);
            Assert.AreEqual(13m, slice.OpeningBalance);
            Assert.AreEqual(10m, slice.ClosingBalance);
            Assert.AreEqual("ABCD"[i].ToString(), slice.Entries.Single().Reference);
        }
        var nextDay = await repository.GetKardexPageAsync(product.Id, warehouse.Id, tiedDay.AddDays(1), tiedDay.AddDays(1), 1, 1);
        Assert.AreEqual(10m, nextDay.OpeningBalance);
        Assert.AreEqual(10m, nextDay.ClosingBalance);
    }

    private sealed class TestFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class TestTenant(Guid tenant, Guid actor) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenant;
        public Guid? CurrentUserId => actor;
        public Guid GetRequiredTenantId() => CurrentTenantId!.Value;
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }
    private sealed class TestTenantGuard : ITenantAccessGuard
    {
        public Task EnsureCanOperateAsync(Guid tenantId, Guid? userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
    private sealed class TestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow { get; } = DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant.ToOffset(TimeSpan.FromHours(-4));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(DateOnly.FromDateTime(ToBusinessTime(UtcNow).DateTime), DateOnly.FromDateTime(ToBusinessTime(UtcNow).DateTime));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-4)), new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-4)));
    }
}
