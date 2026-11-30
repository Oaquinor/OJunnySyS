using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class SalesCatalogIntegrationTests
{
    [TestMethod]
    public async Task SalesCatalog_PaginatesSearchesAndStaysWithinTenant()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa historial " + suffix, "sales-history-" + suffix, "sales-history-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa historial " + suffix, "sales-history-other-" + suffix, "sales-history-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var customer = new Customer(tenant.Id, "Cliente", "Historial", "sales-customer-" + suffix + "@example.test", "8095551212");
        var otherCustomer = new Customer(otherTenant.Id, "Cliente", "Privado", "sales-private-" + suffix + "@example.test", "8095559999");
        var warehouse = new OJunnySyS.Domain.Inventory.Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var otherWarehouse = new OJunnySyS.Domain.Inventory.Warehouse(otherTenant.Id, "MAIN", "Almacén privado");
        var product = new Product(tenant.Id, "SALE-" + suffix[..8], "Servicio", "Servicios", 100m, 0);
        var otherProduct = new Product(otherTenant.Id, "PRIVATE-" + suffix[..8], "Privado", "Servicios", 100m, 0);
        var user = CreateUser(tenant.Id, "sales-history-" + suffix + "@example.test");
        var otherUser = CreateUser(otherTenant.Id, "sales-history-other-" + suffix + "@example.test");
        var sale1 = CreateCreditSale(tenant.Id, "V-HISTORY-A-" + suffix[..8], customer, warehouse, product, user);
        var sale2 = CreateCreditSale(tenant.Id, "V-HISTORY-B-" + suffix[..8], customer, warehouse, product, user);
        var privateSale = CreateCreditSale(otherTenant.Id, "V-HISTORY-PRIVATE-" + suffix[..8], otherCustomer, otherWarehouse, otherProduct, otherUser);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, otherTenant);
            db.Users.AddRange(user, otherUser);
            db.CurrentTenantId = tenant.Id;
            db.Customers.Add(customer); db.Warehouses.Add(warehouse); db.Products.Add(product); db.Sales.AddRange(sale1, sale2);
            await db.SaveChangesAsync();
            db.CurrentTenantId = otherTenant.Id;
            db.Customers.Add(otherCustomer); db.Warehouses.Add(otherWarehouse); db.Products.Add(otherProduct); db.Sales.Add(privateSale);
            await db.SaveChangesAsync();
        }

        var clock = new SalesCatalogTestClock();
        var tenantContext = new SalesCatalogTestTenantContext(tenant.Id, user.Id);
        var factory = new SalesCatalogTestContextFactory(options);
        var repository = new EfSalesRepository(factory, tenantContext, new TenantAccessGuard(factory, clock), clock);
        var firstPage = await repository.GetPageAsync(null, null, 1, 1);
        var secondPage = await repository.GetPageAsync(null, null, 2, 1);
        var searched = await repository.GetPageAsync(sale1.Number, SaleStatus.Completed, 1, 25);
        var crossTenantSearch = await repository.GetPageAsync("PRIVATE", null, 1, 25);

        Assert.AreEqual(2, firstPage.TotalCount);
        Assert.AreEqual(1, firstPage.Items.Count);
        Assert.AreEqual(1, secondPage.Items.Count);
        Assert.AreNotEqual(firstPage.Items[0].Id, secondPage.Items[0].Id);
        Assert.AreEqual(1, searched.TotalCount);
        Assert.AreEqual(sale1.Id, searched.Items.Single().Id);
        Assert.AreEqual(0, crossTenantSearch.TotalCount, "La búsqueda no debe revelar ventas de otra empresa.");
    }

    private static ApplicationUser CreateUser(Guid tenantId, string email) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = "Operador historial",
        UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email,
        NormalizedEmail = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(),
        ConcurrencyStamp = Guid.NewGuid().ToString()
    };

    private static Sale CreateCreditSale(Guid tenantId, string number, Customer customer,
        OJunnySyS.Domain.Inventory.Warehouse warehouse, Product product, ApplicationUser user) =>
        new(tenantId, number, customer, PaymentMethod.Credit,
            [new SaleLine(product.Id, product.Sku, product.DisplayName, 100m, 1)], null, user.Id, .18m,
            Guid.NewGuid(), "MAIN", warehouse.Id, new DateOnly(2026, 12, 30));

    private sealed class SalesCatalogTestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class SalesCatalogTestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa de prueba.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }

    private sealed class SalesCatalogTestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
