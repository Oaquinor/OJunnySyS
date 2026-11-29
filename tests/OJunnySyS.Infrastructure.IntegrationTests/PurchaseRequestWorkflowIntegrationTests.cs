using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PurchaseRequestWorkflowIntegrationTests
{
    [TestMethod]
    public async Task Approved_request_converts_once_into_a_linked_order_with_its_requested_quantities()
    {
        var connectionString = Environment.GetEnvironmentVariable("OJUNNYSYS_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa solicitud " + suffix, "purchase-request-" + suffix, "request-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Solicitante de compras",
            UserName = "request-user-" + suffix + "@example.test", NormalizedUserName = ("request-user-" + suffix + "@example.test").ToUpperInvariant(),
            Email = "request-user-" + suffix + "@example.test", NormalizedEmail = ("request-user-" + suffix + "@example.test").ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var product = new Product(tenant.Id, "REQUEST-" + suffix[..8], "Producto solicitado", "Prueba", 100m, 0, initialUnitCost: 20m);
        var supplier = new Supplier(tenant.Id, "Proveedor de prueba", null, string.Empty, string.Empty);
        await using (var seed = new StoreDbContext(options))
        {
            await seed.Database.MigrateAsync();
            seed.CurrentTenantId = tenant.Id;
            seed.Tenants.Add(tenant);
            seed.Users.Add(user);
            seed.Warehouses.Add(warehouse);
            seed.Products.Add(product);
            seed.Suppliers.Add(supplier);
            await seed.SaveChangesAsync();
        }

        var clock = new SystemBusinessClock("America/Santo_Domingo");
        var context = new TestTenantContext(tenant.Id, user.Id);
        var factory = new TestContextFactory(options);
        var repository = new EfPurchaseRequestRepository(factory, context, new TenantAccessGuard(factory, clock));
        var request = await repository.CreateAsync(new CreatePurchaseRequest(warehouse.Id,
            DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime).AddDays(2), "Reposición validada",
            [new PurchaseRequestLineRequest(product.Id, 7, 0m)]), user.Id,
            DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime));
        request = await repository.SubmitAsync(request.Id, request.Revision);
        request = await repository.ApproveAsync(request.Id, user.Id, new PurchaseRequestDecisionRequest(request.Revision, "Autorizada"), clock.UtcNow);
        request = await repository.ConvertToOrderAsync(request.Id, new ConvertPurchaseRequestRequest(supplier.Id, "Solicitud " + request.Number, null, request.Revision),
            DateOnly.FromDateTime(clock.ToBusinessTime(clock.UtcNow).DateTime));

        Assert.AreEqual(PurchaseRequestStatus.ConvertedToOrder, request.Status);
        Assert.IsNotNull(request.PurchaseOrderId);
        await using var verify = new StoreDbContext(options);
        verify.CurrentTenantId = tenant.Id;
        var order = await verify.PurchaseOrders.Include(x => x.Lines).SingleAsync(x => x.Id == request.PurchaseOrderId);
        Assert.AreEqual(request.Id, order.PurchaseRequestId);
        Assert.AreEqual(7, order.Lines.Single().Quantity);
        Assert.AreEqual(20m, order.Lines.Single().UnitCost, "Si no se especifica una estimación, conserva el costo promedio del artículo.");
        Assert.AreEqual(1, await verify.PurchaseOrders.CountAsync(x => x.PurchaseRequestId == request.Id));
    }

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class TestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Test tenant missing.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }
}
