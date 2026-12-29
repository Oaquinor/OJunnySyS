using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class AdministrativeInvoiceIntegrationTests
{
    [TestMethod]
    public async Task ReceivablesActions_AreIndependentAndLegacyRolesRemainCompatible()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var tenant = new Tenant("Empresa cartera C08", "receivable-actions-c08", "receivable-actions-c08@example.test", "America/Santo_Domingo");
        var actor = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador C08",
            EmailConfirmed = true, UserName = "receivable-c08@example.test", NormalizedUserName = "RECEIVABLE-C08@EXAMPLE.TEST",
            Email = "receivable-c08@example.test", SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var other = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Otro operador C08",
            EmailConfirmed = true, UserName = "receivable-other-c08@example.test", NormalizedUserName = "RECEIVABLE-OTHER-C08@EXAMPLE.TEST",
            Email = "receivable-other-c08@example.test", SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var roleId = Guid.NewGuid();
        var otherRoleId = Guid.NewGuid();
        var customer = new Customer(tenant.Id, "Cliente", "C08", "customer-c08@example.test", "8095550114");
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var register = new PosRegister(tenant.Id, "MAIN", "Facturación central", warehouse.Id);
        var product = new Product(tenant.Id, "C08ITEM", "Artículo C08", "Pruebas", 100m, 10, initialUnitCost: 25m);
        var clock = new TestClock();
        var cashLedger = new ChartAccount(tenant.Id, "1000", "Caja", AccountType.Asset);
        var cash = new TenantPaymentMethod(tenant.Id, "cash", "Efectivo", PaymentMethodType.Cash, ledgerAccountId: cashLedger.Id);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant);
            db.Users.AddRange(actor, other);
            db.Roles.AddRange(
                new IdentityRole<Guid> { Id = roleId, Name = TenantRoleIdentity.CustomRoleName(tenant.Id, roleId) },
                new IdentityRole<Guid> { Id = otherRoleId, Name = TenantRoleIdentity.CustomRoleName(tenant.Id, otherRoleId) });
            db.UserRoles.AddRange(
                new IdentityUserRole<Guid> { UserId = actor.Id, RoleId = roleId },
                new IdentityUserRole<Guid> { UserId = other.Id, RoleId = otherRoleId });
            db.RoleClaims.AddRange(
                new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.SalesInvoicesManage },
                new IdentityRoleClaim<Guid> { RoleId = otherRoleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.ReceivablesManage });
            db.Customers.Add(customer); db.Warehouses.Add(warehouse); db.PosRegisters.Add(register); db.Products.Add(product);
            db.WarehouseStocks.Add(new WarehouseStock(tenant.Id, warehouse.Id, product.Id, 10));
            db.TenantPaymentMethods.Add(cash);
            db.ChartAccounts.AddRange(cashLedger,
                new ChartAccount(tenant.Id, "1100", "Cuentas por cobrar", AccountType.Asset),
                new ChartAccount(tenant.Id, "1200", "Inventario", AccountType.Asset),
                new ChartAccount(tenant.Id, "2100", "Impuesto por pagar", AccountType.Liability),
                new ChartAccount(tenant.Id, "4000", "Ventas", AccountType.Revenue),
                new ChartAccount(tenant.Id, "5000", "Costo de ventas", AccountType.Expense));
            db.CashSessions.Add(new OJunnySyS.Domain.Cash.CashSession(tenant.Id, register.Code, 100m, actor.Id));
            await db.SaveChangesAsync();
        }
        async Task SetPermissions(params string[] permissions)
        {
            await using var db = new StoreDbContext(options);
            var old = await db.RoleClaims.Where(c => c.RoleId == roleId && c.ClaimType == TenantPermissions.ClaimType
                && c.ClaimValue != TenantPermissions.SalesInvoicesManage).ToListAsync();
            db.RoleClaims.RemoveRange(old);
            db.RoleClaims.AddRange(permissions.Select(permission => new IdentityRoleClaim<Guid>
                { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = permission }));
            await db.SaveChangesAsync();
        }
        var context = new TestTenant(tenant.Id, actor.Id); var factory = new TestFactory(options);
        var access = new TenantAccessGuard(factory, clock);
        var repository = new EfSalesRepository(factory, context, access, clock);
        var sales = new SalesInvoiceService(repository, clock);
        var receivables = new EfReceivablesRepository(factory, context, access, clock);
        var input = new PrepareSalesInvoiceRequest(customer.Id, register.Code, clock.Today.AddDays(15), [new CheckoutLine(product.Id, 2)]);
        var preview = await sales.PrepareAsync(input, actor.Id);
        var request = new CustomerReceiptRequest(Guid.NewGuid(), 25m, cash.Id, "C08 cobro", register.Code);
        var command = new IssueSalesInvoiceRequest(Guid.NewGuid(), input, preview.PricingVersion);
        await SetPermissions(TenantPermissions.ReceivablesView);
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => sales.IssueAsync(command with { InitialReceipt = request }, actor.Id));
        var sale = await sales.IssueAsync(command, actor.Id);
        Assert.AreEqual(preview.Total, sale.BalanceDue);
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.RecordCustomerReceiptAsync(sale.Id, actor.Id, request));
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.HistoryAsync(actor.Id, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.RecordCustomerReceiptAsync(sale.Id, other.Id, request),
            "El actor no puede suplantar a otro usuario autorizado de la misma empresa.");

        await SetPermissions(TenantPermissions.ReceivablesView, TenantPermissions.ReceivablesCollect);
        var paid = await receivables.RecordCustomerReceiptAsync(sale.Id, actor.Id, request);
        Assert.AreEqual(preview.Total - 25m, paid.BalanceDue);
        Assert.AreEqual(sale.Id, (await receivables.RecordCustomerReceiptAsync(sale.Id, actor.Id, request)).Id);
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.HistoryAsync(actor.Id, CancellationToken.None),
            "Registrar cobros no permite consultar los recibos de otros operadores.");

        await SetPermissions(TenantPermissions.ReceivablesView, TenantPermissions.ReceivablesHistory);
        var history = await receivables.HistoryAsync(actor.Id, CancellationToken.None);
        var receipt = history.Single();
        Assert.AreEqual(25m, receipt.Amount);
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.RecordCustomerReceiptAsync(sale.Id, actor.Id, request with { IdempotencyKey = Guid.NewGuid() }));
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.ReverseCashAsync(receipt.Id, actor.Id, "Motivo C08", CancellationToken.None));
        await SetPermissions(TenantPermissions.ReceiptReverse);
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.ReverseCashAsync(receipt.Id, actor.Id, "Motivo C08", CancellationToken.None));
        await SetPermissions(TenantPermissions.ReceivablesView, TenantPermissions.ReceivablesHistory, TenantPermissions.ReceiptReverse);
        var reverseNumber = await receivables.ReverseCashAsync(receipt.Id, actor.Id, "Motivo C08", CancellationToken.None);
        Assert.IsFalse(string.IsNullOrWhiteSpace(reverseNumber));
        Assert.AreEqual(2, (await receivables.HistoryAsync(actor.Id, CancellationToken.None)).Count);
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.ReverseCashAsync(receipt.Id, actor.Id, "Motivo C08", CancellationToken.None));
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.RecordCustomerReceiptAsync(sale.Id, actor.Id, request with { IdempotencyKey = Guid.NewGuid() }));

        await SetPermissions(TenantPermissions.ReceivablesManage);
        Assert.AreEqual(2, (await receivables.HistoryAsync(actor.Id, CancellationToken.None)).Count);
        var legacy = await receivables.RecordCustomerReceiptAsync(sale.Id, actor.Id, request with { IdempotencyKey = Guid.NewGuid(), Amount = 10m });
        Assert.AreEqual(preview.Total - 10m, legacy.BalanceDue);
        await using var verify = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(3, await verify.CustomerReceipts.CountAsync());
        Assert.AreEqual(10m, await verify.CustomerReceipts.SumAsync(x => x.Amount));
        Assert.AreEqual(3, await verify.CashMovements.CountAsync());
        var entries = await verify.JournalEntries.Where(x => x.SourceType == "CUSTOMERRECEIPT").Include(x => x.Lines).ToListAsync();
        Assert.AreEqual(3, entries.Count);
        Assert.IsTrue(entries.All(x => x.TotalDebit == x.TotalCredit));
    }
    [TestMethod]
    public async Task ManualPriceRequiresPermissionAndPreservesOriginalReviewAndReplay()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var tenant = new Tenant("Empresa facturación", "manual-invoice-it", "manual-invoice-it@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Empresa privada facturación", "manual-invoice-private-it", "manual-invoice-private-it@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Facturador",
            EmailConfirmed = true, UserName = "manual-invoice-it@example.test", NormalizedUserName = "MANUAL-INVOICE-IT@EXAMPLE.TEST", Email = "manual-invoice-it@example.test",
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var roleId = Guid.NewGuid();
        var customer = new Customer(tenant.Id, "Cliente", "Factura", "customer-invoice@example.test", "8095550104");
        var privateCustomer = new Customer(otherTenant.Id, "Cliente", "Privado", "private-invoice@example.test", "8095550105");
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var register = new PosRegister(tenant.Id, "MAIN", "Facturación central", warehouse.Id);
        var product = new Product(tenant.Id, "INVOICE-ITEM", "Artículo de factura", "Pruebas", 100m, 10, initialUnitCost: 25m);
        var list = new PriceList(tenant.Id, "Mayorista");
        var price = new ProductPrice(tenant.Id, list.Id, product.Id, 80m);
        var clock = new TestClock();
        var sequence = new NcfSequence(tenant.Id, "B02", 1, 100, clock.Today.AddYears(1));
        var bank = new ChartAccount(tenant.Id, "1010", "Banco", AccountType.Asset);
        var payment = new TenantPaymentMethod(tenant.Id, "transfer", "Transferencia", PaymentMethodType.Transfer, ledgerAccountId: bank.Id);
        var cardMethod = new TenantPaymentMethod(tenant.Id, "card", "Tarjeta", PaymentMethodType.Card, ledgerAccountId: bank.Id);
        var cashLedger = new ChartAccount(tenant.Id, "1000", "Caja", AccountType.Asset);
        var cashMethod = new TenantPaymentMethod(tenant.Id, "cash", "Efectivo", PaymentMethodType.Cash, ledgerAccountId: cashLedger.Id);
        var destinationLedger = new ChartAccount(tenant.Id, "1020", "Banco del punto", AccountType.Asset);
        var destinationBank = new OJunnySyS.Domain.Banking.BankAccount(tenant.Id, "Cuenta del punto", "Banco de prueba", "1234", tenant.CurrencyCode, destinationLedger.Id);
        register.SetPaymentDestinations([(payment.Id, destinationBank.Id)], register.Revision);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync(); db.CurrentTenantId = tenant.Id;
            db.Tenants.AddRange(tenant, otherTenant); db.Users.Add(user);
            db.Roles.Add(new IdentityRole<Guid> { Id = roleId, Name = TenantRoleIdentity.CustomRoleName(tenant.Id, roleId) });
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = roleId });
            db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.SalesInvoicesManage }); db.Customers.Add(customer);
            db.Warehouses.Add(warehouse); db.PosRegisters.Add(register); db.Products.Add(product);
            db.WarehouseStocks.Add(new WarehouseStock(tenant.Id, warehouse.Id, product.Id, 10));
            db.PriceLists.Add(list); db.ProductPrices.Add(price); db.NcfSequences.Add(sequence);
            db.TenantPaymentMethods.AddRange(payment, cashMethod, cardMethod);
            db.BankAccounts.Add(destinationBank);
            db.ChartAccounts.AddRange(bank, destinationLedger, cashLedger,
                new ChartAccount(tenant.Id, "1100", "Cuentas por cobrar", AccountType.Asset),
                new ChartAccount(tenant.Id, "1200", "Inventario", AccountType.Asset),
                new ChartAccount(tenant.Id, "2100", "Impuesto por pagar", AccountType.Liability),
                new ChartAccount(tenant.Id, "4000", "Ventas", AccountType.Revenue),
                new ChartAccount(tenant.Id, "5000", "Costo de ventas", AccountType.Expense));
            await db.SaveChangesAsync();
        }
        await using (var otherDb = new StoreDbContext(options) { CurrentTenantId = otherTenant.Id })
        { otherDb.Customers.Add(privateCustomer); await otherDb.SaveChangesAsync(); }
        var context = new TestTenant(tenant.Id, user.Id); var factory = new TestFactory(options);
        var access = new TenantAccessGuard(factory, clock);
        var repository = new EfSalesRepository(factory, context, access, clock);
        var service = new SalesInvoiceService(repository, clock);
        var input = new PrepareSalesInvoiceRequest(customer.Id, register.Code, clock.Today.AddDays(30),
            [new CheckoutLine(product.Id, 2)], PriceListId: list.Id, FiscalNcfType: "B02");
        var manual = input with { ManualPrices = [new SalesInvoiceManualPrice(product.Id, 70m, "Acuerdo de precio", tenant.CurrencyCode)] };
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => service.PrepareAsync(manual,user.Id));
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => service.SaveDraftAsync(null,new("Sin autorización",manual),user.Id));
        await using (var grant = new StoreDbContext(options))
        {
            grant.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.SalesPricesOverride });
            await grant.SaveChangesAsync();
        }
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.PrepareAsync(manual with { ManualPrices = [manual.ManualPrices![0] with { CurrencyCode = "USD" }] },user.Id));
        var draft = await service.SaveDraftAsync(null,new("Manual",manual),user.Id);
        Assert.AreEqual(70m,(await service.GetDraftAsync(draft.Id,user.Id))!.Invoice.ManualPrices![0].UnitPrice);
        var review = await service.PrepareAsync(manual,user.Id);
        Assert.AreEqual(165.20m,review.Total); Assert.AreEqual(80m,review.Lines[0].CatalogUnitPrice);
        await using (var db = new StoreDbContext(options){ CurrentTenantId=tenant.Id })
        { (await db.ProductPrices.SingleAsync()).SetUnitPrice(81m); await db.SaveChangesAsync(); }
        var key = Guid.NewGuid();
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.IssueAsync(new(key,manual,review.PricingVersion,draft.Id,draft.Revision),user.Id));
        review = await service.PrepareAsync(manual,user.Id);
        var cmd = new IssueSalesInvoiceRequest(key,manual,review.PricingVersion,draft.Id,draft.Revision);
        await using (var revoke = new StoreDbContext(options))
        {
            var claim = await revoke.RoleClaims.SingleAsync(x => x.RoleId == roleId && x.ClaimValue == TenantPermissions.SalesPricesOverride);
            revoke.RoleClaims.Remove(claim); await revoke.SaveChangesAsync();
        }
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => service.IssueAsync(cmd,user.Id));
        await using (var restore = new StoreDbContext(options))
        {
            restore.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.SalesPricesOverride }); await restore.SaveChangesAsync();
        }
        var sale = await service.IssueAsync(cmd,user.Id);
        Assert.AreEqual(sale.Id,(await service.IssueAsync(cmd,user.Id)).Id);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.IssueAsync(cmd with { Invoice = manual with { ManualPrices = [manual.ManualPrices![0] with { Reason="Otro motivo" }] } },user.Id));
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.IssueAsync(cmd with { Invoice = manual with { ManualPrices = [manual.ManualPrices![0] with { UnitPrice=71m }] } },user.Id));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.IssueAsync(cmd with { DraftId=null, ExpectedDraftRevision=null,
            Invoice = manual with { ManualPrices = [manual.ManualPrices![0] with { Reason="Otro motivo" }] } },user.Id));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.IssueAsync(cmd with { DraftId=null, ExpectedDraftRevision=null,
            Invoice = manual with { ManualPrices = [manual.ManualPrices![0] with { UnitPrice=71m }] } },user.Id));
        await using var verify = new StoreDbContext(options){ CurrentTenantId = tenant.Id };
        var persisted = await verify.Sales.Include(x=>x.Lines).SingleAsync(); var line = persisted.Lines.Single();
        Assert.AreEqual(81m,line.CatalogUnitPrice); Assert.AreEqual(70m,line.UnitPrice); Assert.AreEqual("Acuerdo de precio",line.ManualPriceReason);
        Assert.AreEqual(tenant.CurrencyCode,line.ManualPriceCurrency); Assert.AreEqual(8m,(await verify.WarehouseStocks.SingleAsync()).Quantity);
    }

    [TestMethod]
    public async Task Invoice_ReviewsBeforeIssuingRollsBackStalePricesAndPostsExactlyOnceWithoutOpeningCash()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var tenant = new Tenant("Empresa facturación", "invoice-it", "invoice-it@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Empresa privada facturación", "invoice-private-it", "invoice-private-it@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser { Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Facturador",
            EmailConfirmed = true, UserName = "invoice-it@example.test", NormalizedUserName = "INVOICE-IT@EXAMPLE.TEST", Email = "invoice-it@example.test",
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var roleId = Guid.NewGuid();
        var customer = new Customer(tenant.Id, "Cliente", "Factura", "customer-invoice@example.test", "8095550104");
        var privateCustomer = new Customer(otherTenant.Id, "Cliente", "Privado", "private-invoice@example.test", "8095550105");
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var register = new PosRegister(tenant.Id, "MAIN", "Facturación central", warehouse.Id);
        var product = new Product(tenant.Id, "INVOICE-ITEM", "Artículo de factura", "Pruebas", 100m, 10, initialUnitCost: 25m);
        var list = new PriceList(tenant.Id, "Mayorista");
        var price = new ProductPrice(tenant.Id, list.Id, product.Id, 80m);
        var clock = new TestClock();
        var sequence = new NcfSequence(tenant.Id, "B02", 1, 100, clock.Today.AddYears(1));
        var bank = new ChartAccount(tenant.Id, "1010", "Banco", AccountType.Asset);
        var payment = new TenantPaymentMethod(tenant.Id, "transfer", "Transferencia", PaymentMethodType.Transfer, ledgerAccountId: bank.Id);
        var cardMethod = new TenantPaymentMethod(tenant.Id, "card", "Tarjeta", PaymentMethodType.Card, ledgerAccountId: bank.Id);
        var cashLedger = new ChartAccount(tenant.Id, "1000", "Caja", AccountType.Asset);
        var cashMethod = new TenantPaymentMethod(tenant.Id, "cash", "Efectivo", PaymentMethodType.Cash, ledgerAccountId: cashLedger.Id);
        var destinationLedger = new ChartAccount(tenant.Id, "1020", "Banco del punto", AccountType.Asset);
        var destinationBank = new OJunnySyS.Domain.Banking.BankAccount(tenant.Id, "Cuenta del punto", "Banco de prueba", "1234", tenant.CurrencyCode, destinationLedger.Id);
        register.SetPaymentDestinations([(payment.Id, destinationBank.Id)], register.Revision);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync(); db.CurrentTenantId = tenant.Id;
            db.Tenants.AddRange(tenant, otherTenant); db.Users.Add(user);
            db.Roles.Add(new IdentityRole<Guid> { Id = roleId, Name = TenantRoleIdentity.CustomRoleName(tenant.Id, roleId) });
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = roleId });
            db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.SalesInvoicesManage }); db.Customers.Add(customer);
            db.Warehouses.Add(warehouse); db.PosRegisters.Add(register); db.Products.Add(product);
            db.WarehouseStocks.Add(new WarehouseStock(tenant.Id, warehouse.Id, product.Id, 10));
            db.PriceLists.Add(list); db.ProductPrices.Add(price); db.NcfSequences.Add(sequence);
            db.TenantPaymentMethods.AddRange(payment, cashMethod, cardMethod);
            db.BankAccounts.Add(destinationBank);
            db.ChartAccounts.AddRange(bank, destinationLedger, cashLedger,
                new ChartAccount(tenant.Id, "1100", "Cuentas por cobrar", AccountType.Asset),
                new ChartAccount(tenant.Id, "1200", "Inventario", AccountType.Asset),
                new ChartAccount(tenant.Id, "2100", "Impuesto por pagar", AccountType.Liability),
                new ChartAccount(tenant.Id, "4000", "Ventas", AccountType.Revenue),
                new ChartAccount(tenant.Id, "5000", "Costo de ventas", AccountType.Expense));
            await db.SaveChangesAsync();
        }
        await using (var otherDb = new StoreDbContext(options) { CurrentTenantId = otherTenant.Id })
        { otherDb.Customers.Add(privateCustomer); await otherDb.SaveChangesAsync(); }
        var context = new TestTenant(tenant.Id, user.Id); var factory = new TestFactory(options);
        var access = new TenantAccessGuard(factory, clock);
        var repository = new EfSalesRepository(factory, context, access, clock);
        var service = new SalesInvoiceService(repository, clock);
        var input = new PrepareSalesInvoiceRequest(customer.Id, register.Code, clock.Today.AddDays(30),
            [new CheckoutLine(product.Id, 2)], PriceListId: list.Id, FiscalNcfType: "B02");
        var draft = await service.SaveDraftAsync(null, new("Factura en preparación", input), user.Id);
        Assert.AreEqual(draft.Id, (await service.GetDraftAsync(draft.Id, user.Id))!.Id);
        Assert.AreEqual(1, (await service.GetDraftsAsync(1, user.Id)).TotalCount);
        var changedDraft = await service.SaveDraftAsync(draft.Id, new("Factura revisada", input, draft.Revision), user.Id);
        Assert.AreEqual(1L, changedDraft.Revision);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.SaveDraftAsync(draft.Id,
            new("Edición obsoleta", input, draft.Revision), user.Id));
        var cancelled = await service.SaveDraftAsync(null, new("Borrador descartado", input), user.Id);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.CancelDraftAsync(cancelled.Id, 10, user.Id));
        var cancelledResult = await service.CancelDraftAsync(cancelled.Id, cancelled.Revision, user.Id);
        Assert.AreEqual(SalesInvoiceDraftStatus.Cancelled, cancelledResult.Status);
        Assert.AreEqual(cancelled.Id, (await service.GetDraftsAsync(1, user.Id, status: SalesInvoiceDraftStatus.Cancelled)).Items.Single().Id);
        Assert.AreEqual(SalesInvoiceDraftStatus.Cancelled, (await service.GetDraftAsync(cancelled.Id, user.Id))!.Status);
        await Assert.ThrowsAsync<DomainException>(() => service.SaveDraftAsync(cancelled.Id, new("Reabrir", input, cancelledResult.Revision), user.Id));
        var preview = await service.PrepareAsync(input, user.Id);
        Assert.AreEqual(188.80m, preview.Total);
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            Assert.AreEqual(0, await db.Sales.CountAsync());
            Assert.AreEqual(0, await db.InventoryMovements.CountAsync());
            Assert.AreEqual(0, await db.JournalEntries.CountAsync());
            Assert.AreEqual(1L, (await db.NcfSequences.SingleAsync()).NextNumber);
            (await db.ProductPrices.SingleAsync()).SetUnitPrice(81m); await db.SaveChangesAsync();
        }
        var key = Guid.NewGuid();
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => service.IssueAsync(new(key, input, preview.PricingVersion, draft.Id, changedDraft.Revision), user.Id));
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            Assert.AreEqual(10, (await db.WarehouseStocks.SingleAsync()).Quantity);
            Assert.AreEqual(10, (await db.Products.SingleAsync()).StockOnHand);
            Assert.AreEqual(1L, (await db.PosRegisters.SingleAsync()).SaleNextNumber);
            Assert.AreEqual(1L, (await db.NcfSequences.SingleAsync()).NextNumber);
            Assert.AreEqual(0, await db.Sales.CountAsync());
            Assert.AreEqual(0, await db.JournalEntries.CountAsync());
        }
        preview = await service.PrepareAsync(input, user.Id);
        Assert.AreEqual(191.16m, preview.Total);
        var command = new IssueSalesInvoiceRequest(key, input, preview.PricingVersion, draft.Id, changedDraft.Revision);
        command = command with { InitialReceipt = new(Guid.NewGuid(), 50m, payment.Id, "INICIAL", register.Code) };
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => service.IssueAsync(command, user.Id));
        await using (var grant = new StoreDbContext(options))
        {
            grant.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.ReceivablesManage });
            await grant.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(command with { InitialReceipt = command.InitialReceipt! with { Amount = 999m } }, user.Id));
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(command with {
            InitialReceipt = new(Guid.NewGuid(), 50m, cashMethod.Id, "EFECTIVO-SIN-TURNO", register.Code) }, user.Id));
        await using (var rolledBack = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            Assert.AreEqual(0, await rolledBack.Sales.CountAsync());
            Assert.AreEqual(0, await rolledBack.CustomerReceipts.CountAsync());
            Assert.AreEqual(10, (await rolledBack.WarehouseStocks.SingleAsync()).Quantity);
            Assert.AreEqual(1L, (await rolledBack.PosRegisters.SingleAsync()).SaleNextNumber);
            Assert.AreEqual(1L, (await rolledBack.NcfSequences.SingleAsync()).NextNumber);
            Assert.AreEqual(SalesInvoiceDraftStatus.Draft, (await rolledBack.SalesInvoiceDrafts.SingleAsync(x => x.Id == draft.Id)).Status);
        }

        var issued = await service.IssueAsync(command, user.Id);
        var emittedDraft = await service.GetDraftAsync(draft.Id, user.Id);
        Assert.AreEqual(SalesInvoiceDraftStatus.Issued, emittedDraft!.Status);
        Assert.AreEqual(issued.Id, emittedDraft.IssuedSaleId);
        Assert.AreEqual(0, (await service.GetDraftsAsync(1, user.Id)).TotalCount);
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(command with { IdempotencyKey = Guid.NewGuid() }, user.Id));
        Assert.AreEqual(SaleOrigin.AdministrativeInvoice, issued.Origin);
        Assert.AreEqual(141.16m, issued.BalanceDue);
        Assert.AreEqual(50m, issued.AmountPaid);
        Assert.AreEqual("B0200000001", issued.FiscalNcf);
        await using (var persisted = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var stored = await persisted.Sales.AsNoTracking().Include(x => x.Lines).SingleAsync(x => x.Id == issued.Id);
            var storedPricingVersion = SalesInvoicePricing.Version(stored.Lines);
            Assert.AreEqual(command.ExpectedPricingVersion, storedPricingVersion,
                "El precio calculado en la vista previa debe coincidir con el snapshot persistido; " +
                $"preview: {string.Join(" | ", preview.Lines.Select(x => $"{x.ProductId}:{x.Sku}/{x.Name}/{x.UnitPrice}/{x.TaxRate}/{x.Quantity}/{x.DiscountPercent}"))}; " +
                $"stored: {string.Join(" | ", stored.Lines.Select(x => $"{x.ProductId}:{x.Sku}/{x.ProductName}/{x.UnitPrice}/{x.TaxRate}/{x.Quantity}/{x.DgiiTaxIndicator}/{x.DiscountPercent}"))}");
        }
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        { (await db.ProductPrices.SingleAsync()).SetUnitPrice(82m); await db.SaveChangesAsync(); }
        Assert.AreEqual(issued.Id, (await service.IssueAsync(command, user.Id)).Id, "El reintento conserva el documento aunque cambie el catálogo.");
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(command with { InitialReceipt = null }, user.Id));
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(command with { InitialReceipt = command.InitialReceipt! with { Amount = 60m } }, user.Id));
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => service.IssueAsync(command with {
            Invoice = input with { Lines = [new CheckoutLine(product.Id, 3)] } }, user.Id));
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => repository.CheckoutAsync(new(customer.Id, PaymentMethod.Credit,
            input.Lines, key, register.Code, [], DueDate: input.DueDate, PriceListId: list.Id, FiscalNcfType: "B02"), user.Id));
        await Assert.ThrowsAsync<DomainException>(() => service.PrepareAsync(input with { CustomerId = privateCustomer.Id }, user.Id));
        await Assert.ThrowsAsync<DomainException>(() => service.PrepareAsync(input with { Lines = [new CheckoutLine(Guid.NewGuid(), 1)] }, user.Id));
        await Assert.ThrowsAsync<DomainException>(() => service.PrepareAsync(input with { DueDate = clock.Today.AddDays(-1) }, user.Id));
        var receivables = new EfReceivablesRepository(factory, context, access, clock);
        var open = await receivables.GetOpenReceivablesPageAsync(clock.Today, 1, 25);
        Assert.AreEqual(issued.Id, open.Items.Single().SaleId);
        var paid = await receivables.RecordCustomerReceiptAsync(issued.Id, user.Id, new(Guid.NewGuid(), 50m, payment.Id, "TR-INVOICE"));
        Assert.AreEqual(91.16m, paid.BalanceDue);
        var receipt = await repository.GetSaleReceiptAsync(issued.Id);
        Assert.AreEqual(SaleOrigin.AdministrativeInvoice, receipt!.Origin);
        Assert.AreEqual(2, receipt.Collections!.Count);
        await using var verify = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(1, await verify.Sales.CountAsync());
        Assert.AreEqual(0, await verify.CashSessions.CountAsync());
        Assert.AreEqual(0, await verify.SalePayments.CountAsync());
        Assert.IsTrue(await verify.CustomerReceipts.AllAsync(x => x.LedgerAccountId == destinationLedger.Id));
        var receiptEntries = await verify.JournalEntries.Where(x => x.SourceType == "CUSTOMERRECEIPT").Select(x => x.Id).ToArrayAsync();
        Assert.AreEqual(100m, await verify.JournalEntryLines.Where(x => receiptEntries.Contains(x.JournalEntryId) && x.AccountCode == "1020").SumAsync(x => x.Debit));
        Assert.AreEqual(8, (await verify.WarehouseStocks.SingleAsync()).Quantity);
        Assert.AreEqual(1, await verify.InventoryMovements.CountAsync());
        Assert.AreEqual(2L, (await verify.NcfSequences.SingleAsync()).NextNumber);
        Assert.AreEqual(2L, (await verify.PosRegisters.SingleAsync()).SaleNextNumber);
        var journal = await verify.JournalEntries.Include(x => x.Lines).SingleAsync(x => x.SourceType == "SALE" && x.SourceId == issued.Id);
        var storedSale = await verify.Sales.SingleAsync(x => x.Id == issued.Id);
        var businessDate = DateOnly.FromDateTime(clock.ToBusinessTime(storedSale.CreatedAtUtc).DateTime);
        Assert.AreNotEqual(DateOnly.FromDateTime(storedSale.CreatedAtUtc.UtcDateTime), businessDate,
            "El reloj de la prueba debe cruzar el límite de día UTC.");
        Assert.AreEqual(businessDate, journal.EntryDate);
        Assert.IsTrue(await verify.JournalEntries.Where(x => receiptEntries.Contains(x.Id)).AllAsync(x => x.EntryDate == businessDate),
            "La factura y sus cobros deben compartir la fecha comercial.");
        Assert.AreEqual(journal.TotalDebit, journal.TotalCredit);
        Assert.AreEqual(191.16m, journal.Lines.Single(x => x.AccountCode == "1100").Debit);
        Assert.AreEqual(50m, journal.Lines.Single(x => x.AccountCode == "5000").Debit);
        Assert.IsTrue(journal.Description.Contains("Factura administrativa"));
        await using (var freePrice = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        { (await freePrice.ProductPrices.SingleAsync()).SetUnitPrice(0m); await freePrice.SaveChangesAsync(); }
        var freeInput = input with { Lines = [new CheckoutLine(product.Id, 1)], FiscalNcfType = null };
        var freePreview = await service.PrepareAsync(freeInput, user.Id);
        Assert.AreEqual(0m, freePreview.Total);
        var freeCommand = new IssueSalesInvoiceRequest(Guid.NewGuid(), freeInput, freePreview.PricingVersion);
        var freeSale = await service.IssueAsync(freeCommand, user.Id);
        Assert.AreEqual(freeSale.Id, (await service.IssueAsync(freeCommand, user.Id)).Id);
        await using (var costCheck = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var costEntry = await costCheck.JournalEntries.Include(x => x.Lines).SingleAsync(x => x.SourceType == "SALE" && x.SourceId == freeSale.Id);
            Assert.AreEqual(25m, costEntry.TotalDebit);
            Assert.AreEqual(25m, costEntry.TotalCredit);
            Assert.AreEqual(2, costEntry.Lines.Count);
            Assert.AreEqual(25m, costEntry.Lines.Single(x => x.AccountCode == "5000").Debit);
            Assert.AreEqual(25m, costEntry.Lines.Single(x => x.AccountCode == "1200").Credit);
            Assert.AreEqual(7, (await costCheck.WarehouseStocks.SingleAsync()).Quantity);
            Assert.AreEqual(1, await costCheck.InventoryMovements.CountAsync(x => x.Reference == freeSale.Number));
        }
        await using (var priced = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        { (await priced.ProductPrices.SingleAsync()).SetUnitPrice(100m); await priced.SaveChangesAsync(); }
        var discountedInput = freeInput with { Lines = [new CheckoutLine(product.Id, 1, 10m)] };
        await Assert.ThrowsAsync<DomainException>(() => service.PrepareAsync(discountedInput, user.Id));
        await using (var grantDiscount = new StoreDbContext(options))
        {
            grantDiscount.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.DiscountsApply });
            await grantDiscount.SaveChangesAsync();
        }
        var discountPreview = await service.PrepareAsync(discountedInput, user.Id);
        Assert.AreEqual(90m, discountPreview.Subtotal);
        Assert.AreEqual(16.20m, discountPreview.TaxAmount);
        Assert.AreEqual(106.20m, discountPreview.Total);
        Assert.AreEqual(10m, discountPreview.Lines.Single().DiscountAmount);
        var discountDraft = await service.SaveDraftAsync(null, new("Factura con descuento", discountedInput), user.Id);
        Assert.AreEqual(10m, (await service.GetDraftAsync(discountDraft.Id, user.Id))!.Items!.Single().DiscountPercent);
        var discountCommand = new IssueSalesInvoiceRequest(Guid.NewGuid(), discountedInput, discountPreview.PricingVersion, discountDraft.Id, discountDraft.Revision);
        var discountedSale = await service.IssueAsync(discountCommand, user.Id);
        Assert.AreEqual(106.20m, discountedSale.Total);
        Assert.AreEqual(discountedSale.Id, (await service.IssueAsync(discountCommand, user.Id)).Id);
        Assert.AreEqual(10m, (await repository.GetSaleReceiptAsync(discountedSale.Id))!.Lines.Single().DiscountPercent);
        await Assert.ThrowsAsync<DomainException>(() => service.PrepareAsync(discountedInput with {
            Lines = [new CheckoutLine(product.Id, 1, 10m), new CheckoutLine(product.Id, 1, 20m)] }, user.Id));
        var splitCommand = new IssueSalesInvoiceRequest(Guid.NewGuid(), discountedInput, discountPreview.PricingVersion,
            InitialReceipts: [new(Guid.Parse("00000001-0000-0000-0000-000000000001"), 20m, payment.Id, "DIVIDIDO", register.Code),
                new(Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"), 30m, cardMethod.Id, "TARJETA", register.Code)]);
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(splitCommand with {
            InitialReceipts = [splitCommand.InitialReceipts![0], splitCommand.InitialReceipts[1] with { PaymentMethodId = cashMethod.Id }] }, user.Id));
        await using (var splitRollback = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            Assert.AreEqual(3, await splitRollback.Sales.CountAsync());
            Assert.AreEqual(2, await splitRollback.CustomerReceipts.CountAsync());
            Assert.AreEqual(6, (await splitRollback.WarehouseStocks.SingleAsync()).Quantity);
        }
        var splitSale = await service.IssueAsync(splitCommand, user.Id);
        Assert.AreEqual(56.20m, splitSale.BalanceDue);
        Assert.AreEqual(50m, splitSale.AmountPaid);
        Assert.AreEqual(splitSale.Id, (await service.IssueAsync(splitCommand with { InitialReceipts = splitCommand.InitialReceipts!.Reverse().ToArray() }, user.Id)).Id);
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(splitCommand with {
            InitialReceipts = [splitCommand.InitialReceipts![0]] }, user.Id));
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(splitCommand with {
            InitialReceipts = [splitCommand.InitialReceipts![0], splitCommand.InitialReceipts[1] with { Amount = 31m }] }, user.Id));
        var splitReceipt = await repository.GetSaleReceiptAsync(splitSale.Id);
        Assert.AreEqual(2, splitReceipt!.Collections!.Count);
        Assert.AreEqual(50m, splitReceipt.Collections.Sum(x => x.Amount));
        await using (var close = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            close.AccountingPeriodControls.Add(new AccountingPeriodControl(tenant.Id,
                new DateOnly(clock.Today.Year, clock.Today.Month, 1), user.Id,
                "Cierre de prueba de fecha comercial", clock.UtcNow));
            await close.SaveChangesAsync();
        }
        var closedPreview = await service.PrepareAsync(freeInput, user.Id);
        await Assert.ThrowsAsync<DomainException>(() => service.IssueAsync(new(Guid.NewGuid(), freeInput, closedPreview.PricingVersion), user.Id));
        await using (var closedCheck = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            Assert.AreEqual(4, await closedCheck.Sales.CountAsync());
            Assert.AreEqual(5, (await closedCheck.WarehouseStocks.SingleAsync()).Quantity);
            Assert.AreEqual(5L, (await closedCheck.PosRegisters.SingleAsync()).SaleNextNumber);
        }
        await using (var revoke = new StoreDbContext(options))
        {
            revoke.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = TenantRoleIdentity.ActiveClaimType, ClaimValue = "false" });
            await revoke.SaveChangesAsync();
        }
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => service.PrepareAsync(input, user.Id));
        await Assert.ThrowsExactlyAsync<TenantAccessException>(() => service.IssueAsync(command, user.Id));
    }
    private sealed class TestFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
    private sealed class TestTenant(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Falta empresa.");
        public void SetTenantId(Guid? id) => CurrentTenantId = id;
    }
    private sealed class TestClock : IBusinessClock
    {
        private readonly TimeSpan offset = TimeSpan.FromHours(DateTimeOffset.UtcNow.Hour < 12 ? -12 : 14);
        public DateOnly Today => DateOnly.FromDateTime(ToBusinessTime(UtcNow).DateTime);
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant.ToOffset(offset);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(Today, Today);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), offset).ToUniversalTime(),
             new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), offset).ToUniversalTime());
    }
}
