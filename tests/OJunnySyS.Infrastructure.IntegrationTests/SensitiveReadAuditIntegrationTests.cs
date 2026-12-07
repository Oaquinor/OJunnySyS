using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class SensitiveReadAuditIntegrationTests
{
    [TestMethod]
    public async Task Incoming_fiscal_document_download_is_audited_with_tenant_and_correlation_scope()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa auditoría fiscal " + suffix, "fiscal-audit-" + suffix,
            "fiscal-audit-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa auditoría fiscal " + suffix, "fiscal-audit-other-" + suffix,
            "fiscal-audit-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = CreateUser(tenant.Id, "fiscal-audit-user-" + suffix + "@example.test");
        var otherUser = CreateUser(otherTenant.Id, "fiscal-audit-other-user-" + suffix + "@example.test");

        await using (var setup = new StoreDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.Tenants.AddRange(tenant, otherTenant);
            setup.Users.AddRange(user, otherUser);
            await setup.SaveChangesAsync();
        }

        var tenantContext = new TestTenantContext(tenant.Id, user.Id);
        var factory = new TestContextFactory(options);
        var repository = new EfAuditLogRepository(factory, tenantContext, new TenantAccessGuard(factory, new TestClock()));
        var recordId = Guid.NewGuid();
        await repository.RecordSensitiveReadAsync(new SensitiveReadRequest(recordId,
            SensitiveReadKind.IncomingFiscalDocument, "fiscal-read-trace"));

        await using (var verify = new StoreDbContext(options))
        {
            verify.CurrentTenantId = tenant.Id;
            var audit = await verify.TenantAuditEvents.AsNoTracking().SingleAsync(x => x.EntityId == recordId);
            Assert.AreEqual(tenant.Id, audit.TenantId);
            Assert.AreEqual(user.Id, audit.ActorUserId);
            Assert.AreEqual(AuditAction.SecurityEvent, audit.Action);
            Assert.AreEqual("IncomingFiscalDocumentRead", audit.EventCode);
            Assert.AreEqual("ReceivedElectronicFiscalDocument", audit.EntityType);
            Assert.AreEqual("fiscal-read-trace", audit.CorrelationId);
            Assert.IsNull(audit.ChangedValuesJson);
        }

        await using var otherScope = new StoreDbContext(options);
        otherScope.CurrentTenantId = otherTenant.Id;
        Assert.AreEqual(0, await otherScope.TenantAuditEvents.AsNoTracking().CountAsync(x => x.EntityId == recordId),
            "La auditoría del documento no debe ser visible desde otra empresa.");
    }

    [TestMethod]
    public async Task Customer_profile_read_is_audited_without_customer_content_and_is_tenant_scoped()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa auditoría CRM " + suffix, "crm-audit-" + suffix,
            "crm-audit-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa auditoría CRM " + suffix, "crm-audit-other-" + suffix,
            "crm-audit-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = CreateUser(tenant.Id, "crm-audit-user-" + suffix + "@example.test");
        var otherUser = CreateUser(otherTenant.Id, "crm-audit-other-user-" + suffix + "@example.test");

        await using (var setup = new StoreDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.Tenants.AddRange(tenant, otherTenant);
            setup.Users.AddRange(user, otherUser);
            await setup.SaveChangesAsync();
        }

        var tenantContext = new TestTenantContext(tenant.Id, user.Id);
        var factory = new TestContextFactory(options);
        var repository = new EfAuditLogRepository(factory, tenantContext, new TenantAccessGuard(factory, new TestClock()));
        var customerId = Guid.NewGuid();
        await repository.RecordSensitiveReadAsync(new SensitiveReadRequest(customerId, SensitiveReadKind.CustomerProfile));

        await using (var verify = new StoreDbContext(options))
        {
            verify.CurrentTenantId = tenant.Id;
            var audit = await verify.TenantAuditEvents.AsNoTracking().SingleAsync(x => x.EntityId == customerId);
            Assert.AreEqual(tenant.Id, audit.TenantId);
            Assert.AreEqual(user.Id, audit.ActorUserId);
            Assert.AreEqual(AuditAction.SecurityEvent, audit.Action);
            Assert.AreEqual("CustomerProfileRead", audit.EventCode);
            Assert.AreEqual("CustomerProfile", audit.EntityType);
            Assert.AreEqual("CRM", audit.Module);
            Assert.IsNull(audit.ChangedFieldsJson);
            Assert.IsNull(audit.ChangedValuesJson);
        }

        await using var otherScope = new StoreDbContext(options);
        otherScope.CurrentTenantId = otherTenant.Id;
        Assert.AreEqual(0, await otherScope.TenantAuditEvents.AsNoTracking().CountAsync(x => x.EntityId == customerId),
            "La auditoría de la ficha CRM no debe ser visible desde otra empresa.");
    }

    [TestMethod]
    public async Task Subscription_billing_page_read_is_audited_without_invoice_or_payment_data()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSY_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa auditoría facturación " + suffix, "billing-audit-" + suffix,
            "billing-audit-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa auditoría facturación " + suffix, "billing-audit-other-" + suffix,
            "billing-audit-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = CreateUser(tenant.Id, "billing-audit-user-" + suffix + "@example.test");

        await using (var setup = new StoreDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.Tenants.AddRange(tenant, otherTenant);
            setup.Users.Add(user);
            await setup.SaveChangesAsync();
        }

        var tenantContext = new TestTenantContext(tenant.Id, user.Id);
        var factory = new TestContextFactory(options);
        var repository = new EfAuditLogRepository(factory, tenantContext, new TenantAccessGuard(factory, new TestClock()));
        await repository.RecordSensitiveReadAsync(new SensitiveReadRequest(tenant.Id, SensitiveReadKind.SubscriptionBillingPage));

        await using (var verify = new StoreDbContext(options))
        {
            verify.CurrentTenantId = tenant.Id;
            var audit = await verify.TenantAuditEvents.AsNoTracking().SingleAsync(x => x.EntityId == tenant.Id
                && x.EventCode == "SubscriptionBillingPageRead");
            Assert.AreEqual(tenant.Id, audit.TenantId);
            Assert.AreEqual(user.Id, audit.ActorUserId);
            Assert.AreEqual(AuditAction.SecurityEvent, audit.Action);
            Assert.AreEqual("Suscripciones", audit.Module);
            Assert.AreEqual("TenantSubscription", audit.EntityType);
            Assert.IsNull(audit.ChangedFieldsJson);
            Assert.IsNull(audit.ChangedValuesJson);
        }

        await using var otherScope = new StoreDbContext(options);
        otherScope.CurrentTenantId = otherTenant.Id;
        Assert.AreEqual(0, await otherScope.TenantAuditEvents.AsNoTracking().CountAsync(x => x.EntityId == tenant.Id),
            "La lectura de facturación no debe ser visible desde otra empresa.");
    }

    private static ApplicationUser CreateUser(Guid tenantId, string email) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = "Usuario fiscal",
        UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email,
        NormalizedEmail = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(),
        ConcurrencyStamp = Guid.NewGuid().ToString()
    };

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class TestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; private set; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa de prueba.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }

    private sealed class TestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(DateOnly.FromDateTime(UtcNow.UtcDateTime), DateOnly.FromDateTime(UtcNow.UtcDateTime));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
