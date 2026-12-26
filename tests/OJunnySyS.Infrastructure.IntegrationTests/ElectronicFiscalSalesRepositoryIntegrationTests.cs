using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Fiscal;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class ElectronicFiscalSalesRepositoryIntegrationTests
{
    [TestMethod]
    public async Task E31_preparation_persists_signed_type_snapshot_and_replay_does_not_consume_another_number()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var tenantIdSuffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Comercio e-CF " + tenantIdSuffix, "ecf-sale-" + tenantIdSuffix,
            "owner-" + tenantIdSuffix + "@example.test", "America/Santo_Domingo");
        tenant.UpdateReceiptSettings("Comercio Demo SRL", "101010101", "8095550101", "Av. Principal 123", "010100", "010000",
            "", "", 80, true, true, true, "classic", false, "modern", 12, 0, 0, true, true);
        var userEmail = "ecf-user-" + tenantIdSuffix + "@example.test";
        var user = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Admin", UserName = userEmail,
            NormalizedUserName = userEmail.ToUpperInvariant(), Email = userEmail, NormalizedEmail = userEmail.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var buyer = new Customer(tenant.Id, "Cliente", "Empresa", "buyer-" + tenantIdSuffix + "@example.test", "8095550102",
            "Cliente Empresa SRL", "131880681", "Calle Cliente 42");
        var incompleteBuyer = new Customer(tenant.Id, "Cliente", "Sin RNC", "buyer-no-rnc-" + tenantIdSuffix + "@example.test", "8095550103");
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var product = new Product(tenant.Id, "ECF-ITEM", "Producto e-CF", "General", 118m, 5, taxRateOverride: 0.18m, initialUnitCost: 60m);
        var validSale = CreateSale(tenant.Id, "E31-VALID", buyer, product, warehouse.Id, user.Id);
        var invalidSale = CreateSale(tenant.Id, "E31-NO-RNC", incompleteBuyer, product, warehouse.Id, user.Id);
        var clock = new TestClock();
        var validThrough = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime).AddDays(365);
        var sequence = new ElectronicFiscalSequence(tenant.Id, "31", 1, 5, validThrough);

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant); db.Users.Add(user); db.Customers.AddRange(buyer, incompleteBuyer);
            db.Warehouses.Add(warehouse); db.Products.Add(product); db.Sales.AddRange(validSale, invalidSale);
            db.ElectronicFiscalSequences.Add(sequence);
            await db.SaveChangesAsync();
        }

        var factory = new TestContextFactory(options);
        var tenantContext = new TestTenantContext(tenant.Id, user.Id);
        var validator = new DgiiElectronicFiscalXmlValidator();
        var repository = new EfElectronicFiscalDocumentRepository(factory, tenantContext,
            new TenantAccessGuard(factory, clock), clock, new DgiiConsumerInvoiceXmlBuilder(validator),
            new DgiiElectronicCreditNoteXmlBuilder(validator));

        await Assert.ThrowsAsync<DomainException>(() => repository.PrepareFromSaleAsync(invalidSale.Id, "31", "01"));
        var prepared = await repository.PrepareFromSaleAsync(validSale.Id, "31", "01");
        var replay = await repository.PrepareFromSaleAsync(validSale.Id, "31", "01");

        Assert.AreEqual("31", prepared.DocumentType);
        Assert.AreEqual("E310000000001", prepared.ENcf);
        Assert.IsFalse(prepared.IsConsumerSummary);
        StringAssert.Contains(prepared.UnsignedXml, "<RNCComprador>131880681</RNCComprador>");
        StringAssert.Contains(prepared.UnsignedXml, "<CantidadItem>1</CantidadItem>");
        StringAssert.Contains(prepared.UnsignedXml, $"<FechaVencimientoSecuencia>{validThrough:dd-MM-yyyy}</FechaVencimientoSecuencia>");
        Assert.AreEqual(prepared.Id, replay.Id, "Repetir la preparación devuelve el mismo documento fiscal.");
        await using var verify = new StoreDbContext(options);
        verify.CurrentTenantId = tenant.Id;
        Assert.AreEqual(2, (await verify.ElectronicFiscalSequences.SingleAsync(x => x.Id == sequence.Id)).NextNumber,
            "El rechazo del comprador y el reintento no deben consumir folios adicionales.");
        Assert.AreEqual(1, await verify.ElectronicFiscalDocuments.CountAsync());
    }

    private static Sale CreateSale(Guid tenantId, string number, Customer buyer, Product product, Guid warehouseId, Guid userId)
    {
        var line = new SaleLine(product.Id, product.Sku, product.Name, 100m, 1, 0.18m, 60m,
            dgiiTaxIndicator: DgiiTaxIndicator.Itbis18Percent);
        return new Sale(tenantId, number, buyer, PaymentMethod.Credit, [line], null, userId, 0.18m,
            registerCode: "MAIN", warehouseId: warehouseId, dueDate: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30));
    }

    private sealed class TestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(new StoreDbContext(options));
    }

    private sealed class TestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Missing tenant.");
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }

    private sealed class TestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateOnly Today => DateOnly.FromDateTime(UtcNow.UtcDateTime);
        public DateTimeOffset ToBusinessTime(DateTimeOffset utc) => utc;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(Today, Today);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly startInclusive, DateOnly endInclusive) =>
            (new DateTimeOffset(startInclusive.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                new DateTimeOffset(endInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    }
}
