using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Features.CustomFields;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class CustomFieldIntegrationTests
{
    [TestMethod]
    public async Task CustomFields_AreValidatedPersistedAndIsolatedByTenantAndRecord()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = NewTenant("custom-field-" + suffix, "custom-field-" + suffix + "@example.test");
        var otherTenant = NewTenant("custom-field-other-" + suffix, "custom-field-other-" + suffix + "@example.test");
        var user = NewUser(tenant.Id, "custom-field-user-" + suffix + "@example.test");
        var otherUser = NewUser(otherTenant.Id, "custom-field-other-user-" + suffix + "@example.test");
        var customer = NewCustomer(tenant.Id, "custom-field-customer-" + suffix + "@example.test");
        var privateCustomer = NewCustomer(otherTenant.Id, "custom-field-private-" + suffix + "@example.test");
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, otherTenant);
            db.Users.AddRange(user, otherUser);
            db.CurrentTenantId = tenant.Id;
            db.Customers.Add(customer);
            await db.SaveChangesAsync();
            db.CurrentTenantId = otherTenant.Id;
            db.CurrentUserId = otherUser.Id;
            db.Customers.Add(privateCustomer);
            await db.SaveChangesAsync();
        }

        var tenantContext = new CustomFieldTestTenantContext(tenant.Id, user.Id);
        var factory = new CustomFieldTestContextFactory(options);
        var repository = new EfCustomFieldRepository(factory, tenantContext);
        var service = new CustomFieldService(repository, tenantContext);
        var definition = await service.CreateDefinitionAsync(new(CustomFieldEntityType.Customer,
            "Número de contrato", CustomFieldDataType.Text, IsRequired: true));

        var emptyValues = await service.GetValuesAsync(CustomFieldEntityType.Customer, customer.Id);
        Assert.AreEqual(string.Empty, emptyValues.Single().Value);
        await Assert.ThrowsAsync<DomainException>(() => service.SaveValuesAsync(CustomFieldEntityType.Customer,
            customer.Id, [new(definition.Id, "", ExpectedRevision: null)]));
        await service.SaveValuesAsync(CustomFieldEntityType.Customer, customer.Id,
            [new(definition.Id, "CT-2026-018", ExpectedRevision: null)]);

        var saved = (await service.GetValuesAsync(CustomFieldEntityType.Customer, customer.Id)).Single();
        Assert.AreEqual("CT-2026-018", saved.Value);
        Assert.AreEqual(1, saved.Revision);
        await Assert.ThrowsAsync<DomainException>(() => service.GetValuesAsync(CustomFieldEntityType.Customer, privateCustomer.Id));

        tenantContext.SetTenantId(otherTenant.Id);
        var otherTenantDefinitions = await service.GetDefinitionsAsync(CustomFieldEntityType.Customer);
        Assert.AreEqual(0, otherTenantDefinitions.Count);
        Assert.AreEqual(0, (await service.GetValuesAsync(CustomFieldEntityType.Customer, privateCustomer.Id)).Count);
    }

    private static Tenant NewTenant(string suffix, string email) => new("Empresa " + suffix, suffix, email, "America/Santo_Domingo");
    private static Customer NewCustomer(Guid tenantId, string email) => new(tenantId, "Cliente", "Prueba", email, "8095550101");
    private static ApplicationUser NewUser(Guid tenantId, string email) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, DisplayName = "Operador de atributos", UserName = email,
        NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
        SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
    };

    private sealed class CustomFieldTestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class CustomFieldTestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta la empresa de prueba.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }
}
