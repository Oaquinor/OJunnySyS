using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PosPaymentMethodQrIntegrationTests
{
    [TestMethod]
    public async Task Payment_qr_payload_is_only_available_to_its_active_tenant_method()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("QR tenant " + suffix, "qr-" + suffix, "qr-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("QR other " + suffix, "qr-other-" + suffix, "qr-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var paymentMethod = new TenantPaymentMethod(tenant.Id, "bank-qr", "Transferencia QR", PaymentMethodType.Transfer,
            qrPayload: "bankapp://pay?account=123456&amount=1250.00");
        var otherPaymentMethod = new TenantPaymentMethod(otherTenant.Id, "bank-qr", "QR privado", PaymentMethodType.Transfer,
            qrPayload: "bankapp://pay?account=654321");
        var inactiveMethod = new TenantPaymentMethod(tenant.Id, "inactive-qr", "QR inactivo", PaymentMethodType.Other,
            qrPayload: "bankapp://pay?account=inactive");
        inactiveMethod.SetActive(false, inactiveMethod.Revision);

        await using (var migrationDb = new StoreDbContext(options))
        {
            await migrationDb.Database.MigrateAsync();
        }
        await using (var tenantDb = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            tenantDb.Tenants.Add(tenant);
            tenantDb.TenantPaymentMethods.AddRange(paymentMethod, inactiveMethod);
            await tenantDb.SaveChangesAsync();
        }
        await using (var otherTenantDb = new StoreDbContext(options) { CurrentTenantId = otherTenant.Id })
        {
            otherTenantDb.Tenants.Add(otherTenant);
            otherTenantDb.TenantPaymentMethods.Add(otherPaymentMethod);
            await otherTenantDb.SaveChangesAsync();
        }

        var factory = new TestContextFactory(options);
        var repository = new EfPosPaymentMethodRepository(factory, new TestTenantContext(tenant.Id), new AllowTenantAccessGuard());

        Assert.AreEqual("bankapp://pay?account=123456&amount=1250.00", await repository.GetQrPayloadAsync(paymentMethod.Id));
        Assert.IsNull(await repository.GetQrPayloadAsync(otherPaymentMethod.Id));
        Assert.IsNull(await repository.GetQrPayloadAsync(inactiveMethod.Id));
    }

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(new StoreDbContext(options));
    }

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => null;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new InvalidOperationException("No tenant context.");
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }

    private sealed class AllowTenantAccessGuard : ITenantAccessGuard
    {
        public Task EnsureCanOperateAsync(Guid tenantId, Guid? userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
