using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class CustomerStatementRefundIntegrationTests
{
    [TestMethod]
    public async Task Statement_OffsetsRefundsInPeriodAndOpeningBalanceWithoutCrossingTenants()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var tenant = new Tenant("Empresa reembolsos", "refund-statement", "refund@example.test", "America/Santo_Domingo");
        var other = new Tenant("Empresa privada", "refund-private", "private-refund@example.test", "America/Santo_Domingo");
        var actor = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, UserName = "refund@example.test",
            EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Principal");
        var bank = new ChartAccount(tenant.Id, "1010", "Banco", AccountType.Asset);
        var receivableAccount = new ChartAccount(tenant.Id, "1100", "Cuentas por cobrar", AccountType.Asset);
        var revenueAccount = new ChartAccount(tenant.Id, "4000", "Ventas", AccountType.Revenue);
        var method = new TenantPaymentMethod(tenant.Id, "transfer", "Transferencia", PaymentMethodType.Transfer, ledgerAccountId: bank.Id);
        var product = new Product(tenant.Id, "REFUND", "Artículo", "Pruebas", 1m, 100);
        var cases = new List<(Customer Customer, decimal Paid, int Returned, decimal Refund, decimal Credit)>();
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, other); db.Users.Add(actor);
            db.Warehouses.Add(warehouse); db.ChartAccounts.AddRange(bank, receivableAccount, revenueAccount); db.TenantPaymentMethods.Add(method); db.Products.Add(product);
            foreach (var paid in new[] { 100m, 60m })
            {
                var returned = paid == 100m ? 100 : 70;
                var credit = 100m - paid; var refund = returned - credit;
                var customer = new Customer(tenant.Id, "Cliente", paid.ToString(), $"refund-{paid}@example.test", "8095550101");
                db.Customers.Add(customer);
                var line = new SaleLine(product.Id, product.Sku, product.Name, 1m, 100);
                var sale = new Sale(tenant.Id, $"F-{paid}", customer, PaymentMethod.Credit, [line], null, actor.Id,
                    taxRate: 0m, warehouseId: warehouse.Id, dueDate: new DateOnly(2026, 12, 31));
                sale.RecordPayments([]);
                var receipt = new CustomerReceipt(tenant.Id, sale.Id, customer.Id, actor.Id, Guid.NewGuid(), method.Id,
                    paid, method.Name, method.Type, null, bank.Id, number: $"RC-{paid}");
                sale.RecordReceivablePayment(receipt);
                var returnId = Guid.NewGuid();
                var returnLine = new SaleReturnLine(tenant.Id, Guid.NewGuid(), returnId, line.Id, product.Id,
                    product.Sku, product.Name, returned, 0, 1m, 0m, 0m);
                var note = new SaleReturn(tenant.Id, returnId, sale.Id, $"NC-{paid}", Guid.NewGuid(), [returnLine],
                    credit, refund, method.Id, method.Name, bank.Id, method.Type, null);
                sale.RecordReturn(note);
                Assert.AreEqual(0m, sale.BalanceDue);
                db.Sales.Add(sale);
                db.Entry(sale).Property(x => x.CreatedAtUtc).CurrentValue = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
                db.Entry(receipt).Property(x => x.CreatedAtUtc).CurrentValue = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
                db.Entry(note).Property(x => x.CreatedAtUtc).CurrentValue = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
                cases.Add((customer, paid, returned, refund, credit));
            }
            await db.SaveChangesAsync();
            var futureCustomer = new Customer(tenant.Id, "Cliente", "Registro posterior", "future-cutoff@example.test", "8095550103");
            var futureSale = new Sale(tenant.Id, "POSTED-DEC-06", futureCustomer, PaymentMethod.Credit,
                [new SaleLine(product.Id, product.Sku, product.Name, 300m, 1)], null, actor.Id,
                taxRate: 0m, warehouseId: warehouse.Id, dueDate: new DateOnly(2026, 12, 31));
            db.Customers.Add(futureCustomer); db.Sales.Add(futureSale);
            db.Entry(futureSale).Property(x => x.CreatedAtUtc).CurrentValue = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
            db.JournalEntries.Add(new JournalEntry(tenant.Id, "POST-DEC-06", new DateOnly(2026, 12, 6), "Registro posterior al documento", actor.Id,
                [new JournalEntryLine(tenant.Id, receivableAccount.Id, receivableAccount.Code, receivableAccount.Name, 300m, 0m),
                 new JournalEntryLine(tenant.Id, revenueAccount.Id, revenueAccount.Code, revenueAccount.Name, 0m, 300m)], "SALE", futureSale.Id));
            await db.SaveChangesAsync();
        }
        var privateCustomer = new Customer(other.Id, "Cliente", "Privado", "private-statement@example.test", "8095550102");
        await using (var db = new StoreDbContext(options) { CurrentTenantId = other.Id })
        {
            var privateActor = new ApplicationUser { Id = Guid.NewGuid(), TenantId = other.Id, UserName = "private-refund@example.test",
                SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
            var privateWarehouse = new Warehouse(other.Id, "PRIVATE", "Almacén privado");
            var privateProduct = new Product(other.Id, "PRIVATE", "Producto privado", "Pruebas", 999m, 1);
            db.Users.Add(privateActor); db.Customers.Add(privateCustomer); db.Warehouses.Add(privateWarehouse); db.Products.Add(privateProduct);
            db.Sales.Add(new Sale(other.Id, "PRIVATE-999", privateCustomer, PaymentMethod.Credit,
                [new SaleLine(privateProduct.Id, privateProduct.Sku, privateProduct.Name, 999m, 1)], null, privateActor.Id,
                taxRate: 0m, warehouseId: privateWarehouse.Id, dueDate: new DateOnly(2026, 12, 31)));
            await db.SaveChangesAsync();
        }
        var factory = new TestFactory(options); var context = new TestTenant(tenant.Id, actor.Id); var clock = new TestClock();
        var repository = new EfCustomerRepository(factory, context, new TenantAccessGuard(factory, clock));
        var receivables = new EfReceivablesRepository(factory, context, new TenantAccessGuard(factory, clock), clock);
        var beforeCollections = await receivables.GetOpenReceivablesPageAsync(new DateOnly(2026, 11, 29), 1, 25);
        Assert.AreEqual(200m, beforeCollections.Summary.TotalBalance, "C-02: los cobros y notas posteriores no alteran la cartera histórica.");
        var afterCollections = await receivables.GetOpenReceivablesPageAsync(new DateOnly(2026, 11, 30), 1, 25);
        Assert.AreEqual(40m, afterCollections.Summary.TotalBalance);
        Assert.AreEqual(0m, (await receivables.GetOpenReceivablesPageAsync(new DateOnly(2026, 12, 1), 1, 25)).Summary.TotalBalance);
        Assert.AreEqual(0m, (await receivables.GetOpenReceivablesPageAsync(new DateOnly(2026, 12, 5), 1, 25)).Summary.TotalBalance,
            "La existencia del documento no adelanta su contabilización.");
        Assert.AreEqual(300m, (await receivables.GetOpenReceivablesPageAsync(new DateOnly(2026, 12, 6), 1, 25)).Summary.TotalBalance);
        foreach (var item in cases)
        {
            var november = await repository.GetCustomerStatementDataAsync(item.Customer.Id,
                new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
            Assert.AreEqual(100m - item.Paid, november.OpeningBalance + november.Movements.Sum(x => x.Debit - x.Credit));
            var december = await repository.GetCustomerStatementDataAsync(item.Customer.Id,
                new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
            var report = CustomerStatementBuilder.Build(item.Customer.Id, item.Customer.FullName,
                new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), december);
            Assert.AreEqual(100m - item.Paid, report.OpeningBalance);
            Assert.AreEqual(0m, report.ClosingBalance, "Una devolución reembolsada no crea crédito ficticio.");
            Assert.AreEqual(item.Refund, december.Movements.Where(x => x.Description.StartsWith("Reembolso")).Sum(x => x.Debit));
            var january = await repository.GetCustomerStatementDataAsync(item.Customer.Id,
                new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero));
            Assert.AreEqual(0m, january.OpeningBalance);
            Assert.AreEqual(0, january.Movements.Count);
        }
        var foreign = await repository.GetCustomerStatementDataAsync(privateCustomer.Id,
            new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.AreEqual(0m, foreign.OpeningBalance); Assert.AreEqual(0, foreign.Movements.Count);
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
    private sealed class TestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow { get; } = DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant.ToOffset(TimeSpan.FromHours(-4));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(DateOnly.FromDateTime(ToBusinessTime(UtcNow).DateTime), DateOnly.FromDateTime(ToBusinessTime(UtcNow).DateTime));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-4)), new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-4)));
    }
}
