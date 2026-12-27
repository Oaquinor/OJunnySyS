using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Restaurant;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class RestaurantStationAuthorizationIntegrationTests
{
    [TestMethod]
    public async Task KitchenPreparation_IsDeniedAndAllowedByRoleWithinSameTenant()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");

        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection).Options;
        var tenant = new Tenant("Restaurante de prueba", $"restaurant-auth-{Guid.NewGuid():N}",
            $"restaurant-auth-{Guid.NewGuid():N}@example.test", "America/Santo_Domingo");
        var deniedUser = NewUser(tenant.Id, "cashier");
        var kitchenUser = NewUser(tenant.Id, "kitchen");
        var barUser = NewUser(tenant.Id, "bar");
        var deniedRole = NewRole(tenant.Id);
        var kitchenRole = NewRole(tenant.Id);
        var barRole = NewRole(tenant.Id);
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén de pruebas");
        var register = new PosRegister(tenant.Id, "MAIN", "Terminal de restaurante", warehouse.Id);
        var item = new DiningItem(Guid.NewGuid(), 1m, PrepStation.Kitchen);
        var line = new DiningLine(item, "Artículo de prueba", 100m, 0m, 0m, 100m, AddedBy: kitchenUser.Id);
        var order = new DiningOrder(tenant.Id, 801, kitchenUser.Id, JsonSerializer.Serialize(new[] { line }),
            PrepStation.Kitchen, 100m);
        var barItem = new DiningItem(Guid.NewGuid(), 1m, PrepStation.Bar);
        var barLine = new DiningLine(barItem, "Bebida de prueba", 100m, 0m, 0m, 100m, AddedBy: barUser.Id);
        var barOrder = new DiningOrder(tenant.Id, 802, barUser.Id, JsonSerializer.Serialize(new[] { barLine }),
            PrepStation.Bar, 100m);
        var mixedOrder = new DiningOrder(tenant.Id, 803, kitchenUser.Id,
            JsonSerializer.Serialize(new[] { line, line with { Item = new DiningItem(Guid.NewGuid(), 1m, PrepStation.Kitchen) }, barLine }),
            PrepStation.Kitchen | PrepStation.Bar, 300m);

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant);
            db.Users.AddRange(deniedUser, kitchenUser, barUser);
            db.Roles.AddRange(deniedRole, kitchenRole, barRole);
            db.UserRoles.AddRange(
                new IdentityUserRole<Guid> { UserId = deniedUser.Id, RoleId = deniedRole.Id },
                new IdentityUserRole<Guid> { UserId = kitchenUser.Id, RoleId = kitchenRole.Id },
                new IdentityUserRole<Guid> { UserId = barUser.Id, RoleId = barRole.Id });
            db.RoleClaims.AddRange(RoleClaims(deniedRole.Id, TenantPermissions.PosUse)
                .Concat(RoleClaims(kitchenRole.Id, TenantPermissions.PosUse, TenantPermissions.RestaurantKitchenPrepare))
                .Concat(RoleClaims(barRole.Id, TenantPermissions.PosUse, TenantPermissions.RestaurantBarPrepare)));
            db.Warehouses.Add(warehouse);
            db.PosRegisters.Add(register);
            db.DiningOrders.AddRange(order, barOrder, mixedOrder);
            await db.SaveChangesAsync();
        }

        var clock = new TestClock();
        var deniedRepository = Repository(options, tenant.Id, deniedUser.Id, clock);
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() =>
            deniedRepository.PrepareLineAsync(order.Id, 0, PrepStation.Kitchen, 0));
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() =>
            deniedRepository.PrepareLineAsync(barOrder.Id, 0, PrepStation.Bar, 0));

        await using (var verifyDenied = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var unchanged = await verifyDenied.DiningOrders.SingleAsync(x => x.Id == order.Id);
            Assert.AreEqual(0L, unchanged.Revision, "Un usuario sin permiso no debe alterar la comanda.");
            Assert.IsFalse(JsonSerializer.Deserialize<DiningLine[]>(unchanged.LinesJson)![0].Prepared);
            var unchangedBar = await verifyDenied.DiningOrders.SingleAsync(x => x.Id == barOrder.Id);
            Assert.AreEqual(0L, unchangedBar.Revision);
            Assert.IsFalse(JsonSerializer.Deserialize<DiningLine[]>(unchangedBar.LinesJson)![0].Prepared);
        }

        await Assert.ThrowsExactlyAsync<TenantAccessException>(() =>
            deniedRepository.PrepareAsync(mixedOrder.Id, 0, PrepStation.Kitchen));

        var kitchenRepository = Repository(options, tenant.Id, kitchenUser.Id, clock);
        await kitchenRepository.PrepareAsync(mixedOrder.Id, 0, PrepStation.Kitchen);
        await using (var verifyMixed = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var persisted = await verifyMixed.DiningOrders.SingleAsync(x => x.Id == mixedOrder.Id);
            var lines = JsonSerializer.Deserialize<DiningLine[]>(persisted.LinesJson)!;
            Assert.AreEqual(1L, persisted.Revision);
            Assert.AreEqual(PrepStation.Kitchen, persisted.Ready);
            Assert.IsTrue(lines.Take(2).All(x => x.Prepared), "La operación completa debe actualizar cada artículo de cocina.");
            Assert.IsFalse(lines[2].Prepared, "No debe preparar artículos de barra.");
        }
        await kitchenRepository.PrepareLineAsync(order.Id, 0, PrepStation.Kitchen, 0);
        var barRepository = Repository(options, tenant.Id, barUser.Id, clock);
        await barRepository.PrepareLineAsync(barOrder.Id, 0, PrepStation.Bar, 0);
        await barRepository.PrepareAsync(mixedOrder.Id, 1, PrepStation.Bar);

        await using (var verifyAllowed = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var prepared = await verifyAllowed.DiningOrders.SingleAsync(x => x.Id == order.Id);
            Assert.AreEqual(1L, prepared.Revision);
            Assert.IsTrue(JsonSerializer.Deserialize<DiningLine[]>(prepared.LinesJson)![0].Prepared,
                "El rol autorizado debe completar la acción real y persistirla.");
            var audit = await verifyAllowed.TenantAuditEvents.SingleAsync(x => x.EntityId == order.Id &&
                x.EventCode == "RestaurantPreparationRecorded");
            Assert.AreEqual(kitchenUser.Id, audit.ActorUserId);
            Assert.AreEqual("Cocina", audit.Screen);
            Assert.AreEqual(AuditAction.Updated, audit.Action);
            var mixed = await verifyAllowed.DiningOrders.SingleAsync(x => x.Id == mixedOrder.Id);
            Assert.AreEqual(2L, mixed.Revision);
            Assert.AreEqual(PrepStation.Kitchen | PrepStation.Bar, mixed.Ready);
            Assert.IsTrue(JsonSerializer.Deserialize<DiningLine[]>(mixed.LinesJson)!.All(x => x.Prepared));
            var preparedBar = await verifyAllowed.DiningOrders.SingleAsync(x => x.Id == barOrder.Id);
            Assert.AreEqual(1L, preparedBar.Revision);
            Assert.IsTrue(JsonSerializer.Deserialize<DiningLine[]>(preparedBar.LinesJson)![0].Prepared);
            var barAudit = await verifyAllowed.TenantAuditEvents.SingleAsync(x => x.EntityId == barOrder.Id &&
                x.EventCode == "RestaurantPreparationRecorded");
            Assert.AreEqual(barUser.Id, barAudit.ActorUserId);
            Assert.AreEqual("Barra", barAudit.Screen);
            Assert.AreEqual(AuditAction.Updated, barAudit.Action);
        }
    }

    [TestMethod]
    public async Task DiningOrder_ValidatesCombinedRecipeAndDirectStockWithoutReservingInventory()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");

        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection).Options;
        var tenant = new Tenant("Existencias de restaurante", $"restaurant-stock-{Guid.NewGuid():N}",
            $"restaurant-stock-{Guid.NewGuid():N}@example.test", "America/Santo_Domingo");
        var actor = NewUser(tenant.Id, "waiter");
        var role = NewRole(tenant.Id);
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén de pruebas");
        var register = new PosRegister(tenant.Id, "MAIN", "Terminal de restaurante", warehouse.Id);
        var ingredient = new Product(tenant.Id, "INS-1", "Insumo", "Insumos", 10m, 5, initialUnitCost: 2m);
        var dishA = new Product(tenant.Id, "PLATO-A", "Plato A", "Platos", 100m, 0);
        var dishB = new Product(tenant.Id, "PLATO-B", "Plato B", "Platos", 100m, 0);
        var recipeA = new DiningRecipe(tenant.Id, dishA.Id, [new RecipePart(ingredient.Id, 2m, 1m)]);
        var recipeB = new DiningRecipe(tenant.Id, dishB.Id, [new RecipePart(ingredient.Id, 2m, 1m)]);
        var stock = new WarehouseStock(tenant.Id, warehouse.Id, ingredient.Id, 5m);

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant);
            db.Users.Add(actor);
            db.Roles.Add(role);
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = actor.Id, RoleId = role.Id });
            db.RoleClaims.AddRange(RoleClaims(role.Id, TenantPermissions.PosUse));
            db.Warehouses.Add(warehouse);
            db.PosRegisters.Add(register);
            db.Products.AddRange(ingredient, dishA, dishB);
            db.WarehouseStocks.Add(stock);
            db.DiningRecipes.AddRange(recipeA, recipeB);
            await db.SaveChangesAsync();
        }

        var repository = Repository(options, tenant.Id, actor.Id, new TestClock());
        var board = await repository.GetDiningBoardAsync("PLATO");
        Assert.AreEqual(2, board.Products.Count, "Los platos elaborados no requieren existencias del producto terminado.");
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.SendOrderAsync(804,
            [new DiningItem(dishA.Id, 2m, PrepStation.Kitchen), new DiningItem(dishB.Id, 1m, PrepStation.Bar)]));
        await repository.SendOrderAsync(805, [new DiningItem(dishA.Id, 2m, PrepStation.Kitchen)]);
        var order = (await repository.GetDiningBoardAsync("")).Tickets.Single(x => x.Order.TableNumber == 805);
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.SendOrderAsync(805,
            [new DiningItem(dishA.Id, -1m, PrepStation.Kitchen)], order.Order.Id, order.Order.Revision));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.SendOrderAsync(805,
            [new DiningItem(dishB.Id, 1m, PrepStation.Bar)], order.Order.Id, order.Order.Revision));
        await Assert.ThrowsExactlyAsync<DomainException>(() => repository.SendOrderAsync(805,
            [new DiningItem(ingredient.Id, 2m, PrepStation.Kitchen)], order.Order.Id, order.Order.Revision));
        await repository.SendOrderAsync(805, [new DiningItem(ingredient.Id, 1m, PrepStation.Kitchen)], order.Order.Id, order.Order.Revision);

        await using var verify = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(0, await verify.DiningOrders.CountAsync(x => x.TableNumber == 804));
        var persisted = await verify.DiningOrders.SingleAsync(x => x.Id == order.Order.Id);
        Assert.AreEqual(1L, persisted.Revision, "Los intentos rechazados no cambian la revisión.");
        Assert.AreEqual(2, JsonSerializer.Deserialize<DiningLine[]>(persisted.LinesJson)!.Length);
        Assert.AreEqual(5m, (await verify.WarehouseStocks.SingleAsync(x => x.Id == stock.Id)).Quantity);
        Assert.AreEqual(0, await verify.Sales.CountAsync());
        Assert.AreEqual(0, await verify.JournalEntries.CountAsync());
    }

    private static EfSalesRepository Repository(DbContextOptions<StoreDbContext> options, Guid tenantId, Guid userId, IBusinessClock clock) =>
        new(new TestFactory(options), new TestTenantContext(tenantId, userId), new AllowTenantAccessGuard(), clock);

    private static ApplicationUser NewUser(Guid tenantId, string prefix)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = prefix,
            UserName = email, NormalizedUserName = email.ToUpperInvariant(),
            Email = email, NormalizedEmail = email.ToUpperInvariant(), EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
    }

    private static IdentityRole<Guid> NewRole(Guid tenantId)
    {
        var id = Guid.NewGuid();
        return new IdentityRole<Guid> { Id = id, Name = TenantRoleIdentity.CustomRoleName(tenantId, id) };
    }

    private static IEnumerable<IdentityRoleClaim<Guid>> RoleClaims(Guid roleId, params string[] permissions)
    {
        yield return new() { RoleId = roleId, ClaimType = TenantRoleIdentity.ActiveClaimType, ClaimValue = "true" };
        foreach (var permission in permissions)
            yield return new() { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = permission };
    }

    private sealed class TestFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class TestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa.");
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }

    private sealed class AllowTenantAccessGuard : ITenantAccessGuard
    {
        public Task EnsureCanOperateAsync(Guid tenantId, Guid? userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class TestClock : IBusinessClock
    {
        public DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(Today, Today);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
             new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    }
}
