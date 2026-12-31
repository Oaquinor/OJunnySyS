using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class CustomerAdvanceIntegrationTests
{
    [TestMethod]
    public async Task CustomerAdvance_RegistersIdempotentlyAppliesToReceivableAndPreservesTenantScope()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa anticipos " + suffix, "customer-advance-" + suffix, "advance-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa anticipos " + suffix, "customer-advance-other-" + suffix, "advance-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador anticipos",
            UserName = "advance-user-" + suffix + "@example.test", NormalizedUserName = ("advance-user-" + suffix + "@example.test").ToUpperInvariant(),
            Email = "advance-user-" + suffix + "@example.test", NormalizedEmail = ("advance-user-" + suffix + "@example.test").ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var customer = new Customer(tenant.Id, "Cliente", "Anticipos", "customer-" + suffix + "@example.test", "8095551212");
        var warehouse = new OJunnySyS.Domain.Inventory.Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var product = new Product(tenant.Id, "ADV-" + suffix[..8], "Servicio", "Servicios", 100m, 0);
        var cashAccount = new ChartAccount(tenant.Id, "1000", "Caja y bancos", AccountType.Asset, isSystem: true);
        var receivableAccount = new ChartAccount(tenant.Id, "1100", "Cuentas por cobrar", AccountType.Asset, isSystem: true);
        var advanceAccount = new ChartAccount(tenant.Id, "2300", "Anticipos recibidos de clientes", AccountType.Liability, isSystem: true);
        var method = new TenantPaymentMethod(tenant.Id, "bank-transfer", "Transferencia", PaymentMethodType.Transfer, ledgerAccountId: cashAccount.Id);
        var privateCustomer = new Customer(otherTenant.Id, "Cliente", "Privado", "private-" + suffix + "@example.test", "8095559999");
        var privateAccount = new ChartAccount(otherTenant.Id, "1000", "Caja y bancos", AccountType.Asset, isSystem: true);
        var privateMethod = new TenantPaymentMethod(otherTenant.Id, "bank-transfer", "Transferencia", PaymentMethodType.Transfer, ledgerAccountId: privateAccount.Id);
        var privateAdvance = new CustomerAdvance(otherTenant.Id, privateCustomer.Id, privateCustomer.FullName, "AC-PRIVATE-" + suffix[..6],
            Guid.NewGuid(), Guid.NewGuid(), privateMethod.Id, privateMethod.Name, privateMethod.Type, 250m, null,
            privateAccount.Id, null, "MAIN", new DateOnly(2026, 11, 30));
        var sale = new Sale(tenant.Id, "V-ADV-" + suffix[..8], customer, PaymentMethod.Credit,
            [new SaleLine(product.Id, product.Sku, product.DisplayName, 100m, 1)], null, user.Id, .18m,
            Guid.NewGuid(), "MAIN", warehouse.Id, new DateOnly(2026, 12, 30));

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, otherTenant); db.Users.Add(user); db.CurrentTenantId = tenant.Id;
            db.Customers.Add(customer); db.Warehouses.Add(warehouse); db.Products.Add(product);
            db.ChartAccounts.AddRange(cashAccount, receivableAccount, advanceAccount); db.TenantPaymentMethods.Add(method); db.Sales.Add(sale);
            await db.SaveChangesAsync();
        }
        await using (var otherDb = new StoreDbContext(options))
        {
            otherDb.CurrentTenantId = otherTenant.Id;
            otherDb.Customers.Add(privateCustomer); otherDb.ChartAccounts.Add(privateAccount);
            otherDb.TenantPaymentMethods.Add(privateMethod); otherDb.CustomerAdvances.Add(privateAdvance);
            await otherDb.SaveChangesAsync();
        }
        var clock = new AdvanceTestClock();
        var tenantContext = new AdvanceTestTenantContext(tenant.Id, user.Id);
        var factory = new AdvanceTestContextFactory(options);
        var repository = new EfCustomerAdvanceRepository(factory, tenantContext, new TenantAccessGuard(factory, clock), NullLogger<EfCustomerAdvanceRepository>.Instance);
        var key = Guid.NewGuid();
        var request = new CreateCustomerAdvanceRequest(key, customer.Id, 75m, method.Id, "TR-" + suffix[..6]);
        var created = await repository.RegisterAsync(request, user.Id, new DateOnly(2026, 11, 30));
        var retried = await repository.RegisterAsync(request, user.Id, new DateOnly(2026, 11, 30));
        Assert.AreEqual(created.Id, retried.Id, "Repetir la operación no debe duplicar el anticipo.");
        Assert.AreEqual(1, (await repository.GetAvailableAsync(customer.FullName)).Count);
        Assert.AreEqual(0, (await repository.GetAvailableAsync("Cliente privado")).Count, "El anticipo no debe filtrar datos de otro tenant.");

        var applicationRequest = new CreateCustomerAdvanceApplicationRequest(Guid.NewGuid(), created.Id, sale.Id, 60m);
        var application = await repository.ApplyAsync(applicationRequest, user.Id, new DateOnly(2026, 11, 30));
        var repeatedApplication = await repository.ApplyAsync(applicationRequest, user.Id, new DateOnly(2026, 11, 30));
        Assert.AreEqual(application.Id, repeatedApplication.Id);
        Assert.AreEqual(15m, (await repository.GetAvailableAsync(customer.FullName)).Single().RemainingAmount);
        Assert.AreEqual(40m, (await repository.GetOpenSalesAsync(customer.Id)).Single().BalanceDue);
        Assert.AreEqual(sale.Number, (await repository.GetRecentApplicationsAsync(10)).Single().SaleNumber);

        var salesRepository = new EfSalesRepository(factory, tenantContext, new TenantAccessGuard(factory, clock), clock);
        var printable = await salesRepository.GetSaleReceiptAsync(sale.Id);
        Assert.IsNotNull(printable);
        Assert.AreEqual(100m, printable.Total);
        Assert.AreEqual(40m, printable.BalanceDue, "La factura descuenta el anticipo aplicado una sola vez.");
        var saleDate = DateOnly.FromDateTime(sale.CreatedAtUtc.UtcDateTime);
        var (start, end) = clock.GetUtcRange(saleDate, saleDate);
        var reportSource = await salesRepository.GetSalesReportSourceAsync(start, end, documentNumber: sale.Number);
        Assert.AreEqual(1, reportSource.Sales.Count);
        Assert.AreEqual(60m, reportSource.AppliedAdvances[sale.Id]);
        var report = OJunnySyS.Application.Services.SalesReportBuilder.Build(saleDate, saleDate, start, end,
            reportSource.Sales, clock, reportSource.AppliedAdvances);
        Assert.AreEqual(100m, report.Total);
        var reportDocument = report.Documents!.Single();
        Assert.AreEqual(60m, reportDocument.AppliedAdvance);
        Assert.AreEqual(0m, reportDocument.Collected, "El anticipo aplicado no es un cobro nuevo de la factura.");
        Assert.AreEqual(40m, reportDocument.Balance, "El saldo actual debe coincidir con cuentas por cobrar.");
        await Assert.ThrowsExactlyAsync<OJunnySyS.Domain.Common.DomainException>(() => repository.ApplyAsync(
            new CreateCustomerAdvanceApplicationRequest(Guid.NewGuid(), created.Id, sale.Id, 50m), user.Id, new DateOnly(2026, 11, 30)));

        await using var verify = new StoreDbContext(options);
        verify.CurrentTenantId = tenant.Id;
        var entryIds = await verify.JournalEntries.Where(x => x.SourceType == "CUSTOMERADVANCE" || x.SourceType == "CUSTOMERADVANCEAPPLICATION")
            .Select(x => x.Id).ToArrayAsync();
        var lines = await verify.JournalEntryLines.Where(x => entryIds.Contains(x.JournalEntryId)).ToListAsync();
        Assert.AreEqual(4, lines.Count);
        Assert.AreEqual(75m, lines.Where(x => x.AccountCode == "1000").Sum(x => x.Debit));
        Assert.AreEqual(60m, lines.Where(x => x.AccountCode == "1100").Sum(x => x.Credit));
    }

    private sealed class AdvanceTestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class AdvanceTestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new OJunnySyS.Domain.Tenancy.TenantAccessException("Falta empresa de prueba.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }
    private sealed class AdvanceTestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
