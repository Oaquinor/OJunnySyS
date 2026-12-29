using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Audit;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PurchaseAccountingIntegrationTests
{
    [TestMethod]
    public async Task InventoryAdjustments_AreIdempotentValuedAndPostedWithBalancedLedgerEntries()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var date = new DateOnly(2026, 11, 27);
        var tenant = new Tenant("Empresa ajuste inventario", "inventory-adjustment-it", "inventory-adjustment-it@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Supervisor de inventario",
            UserName = "inventory-adjustment-it@example.test", NormalizedUserName = "INVENTORY-ADJUSTMENT-IT@EXAMPLE.TEST",
            Email = "inventory-adjustment-it@example.test", NormalizedEmail = "INVENTORY-ADJUSTMENT-IT@EXAMPLE.TEST",
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var product = new Product(tenant.Id, "ADJUST-ITEM", "Producto de ajuste", "Prueba", 100m, 10, initialUnitCost: 25m);
        var inventory = new ChartAccount(tenant.Id, "1200", "Inventario", AccountType.Asset);
        var gain = new ChartAccount(tenant.Id, "4190", "Ganancias por sobrante", AccountType.Revenue);
        var loss = new ChartAccount(tenant.Id, "5100", "Pérdidas de inventario", AccountType.Expense);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant); db.Users.Add(user); db.Warehouses.Add(warehouse); db.Products.Add(product);
            db.WarehouseStocks.Add(new WarehouseStock(tenant.Id, warehouse.Id, product.Id, 10));
            db.ChartAccounts.AddRange(inventory, gain, loss);
            await db.SaveChangesAsync();
        }

        var clock = new FixedClock(date);
        var context = new PurchaseTestTenantContext(tenant.Id, user.Id);
        var factory = new PurchaseTestContextFactory(options);
        var inventoryRepository = new EfInventoryOperationsRepository(factory, context, new TenantAccessGuard(factory, clock), clock);
        var increase = new InventoryAdjustmentRequest(Guid.NewGuid(), product.Id, warehouse.Id, 3, 30m, gain.Id, "Conteo físico: tres unidades sobrantes");
        var first = await inventoryRepository.AdjustInventoryAsync(increase, user.Id);
        var replay = await inventoryRepository.AdjustInventoryAsync(increase, user.Id);
        Assert.AreEqual(first.Id, replay.Id, "Repetir la operación devuelve el mismo ajuste.");
        Assert.AreEqual(90m, first.ValuationAmount);
        Assert.AreEqual(13, first.BalanceAfter);
        Assert.IsNotNull(first.JournalEntryNumber);

        var changedReplayRejected = false;
        try
        {
            await inventoryRepository.AdjustInventoryAsync(increase with { QuantityDelta = 4 }, user.Id);
        }
        catch (DomainException) { changedReplayRejected = true; }
        Assert.IsTrue(changedReplayRejected, "Una clave existente no puede representar una cantidad distinta.");

        var decrease = await inventoryRepository.AdjustInventoryAsync(new InventoryAdjustmentRequest(Guid.NewGuid(), product.Id, warehouse.Id,
            -2, null, loss.Id, "Merma verificada en revisión de inventario"), user.Id);
        Assert.AreEqual(11, decrease.BalanceAfter);
        Assert.AreEqual(52.31m, decrease.ValuationAmount);

        var insufficientRejected = false;
        try
        {
            await inventoryRepository.AdjustInventoryAsync(new InventoryAdjustmentRequest(Guid.NewGuid(), product.Id, warehouse.Id,
                -99, null, loss.Id, "Corrección de una cantidad imposible"), user.Id);
        }
        catch (DomainException) { insufficientRejected = true; }
        Assert.IsTrue(insufficientRejected, "El ajuste no puede llevar el stock por debajo de cero.");

        var countKey = Guid.NewGuid();
        var physicalCount = new InventoryAdjustmentRequest(countKey, product.Id, warehouse.Id, 0, null, loss.Id,
            "Conteo físico: ocho unidades verificadas", CountedQuantity: 8);
        var counted = await inventoryRepository.AdjustInventoryAsync(physicalCount, user.Id);
        var countReplay = await inventoryRepository.AdjustInventoryAsync(physicalCount, user.Id);
        Assert.AreEqual(8, counted.BalanceAfter);
        Assert.AreEqual(8, counted.CountedQuantity);
        Assert.AreEqual(-3, counted.QuantityDelta, "El servidor calcula la diferencia contra el saldo bloqueado.");
        Assert.AreEqual(counted.Id, countReplay.Id, "El reintento del conteo no vuelve a ajustar existencias.");
        var changedCountReplayRejected = false;
        try
        {
            await inventoryRepository.AdjustInventoryAsync(physicalCount with { CountedQuantity = 9 }, user.Id);
        }
        catch (DomainException) { changedCountReplayRejected = true; }
        Assert.IsTrue(changedCountReplayRejected, "Una misma clave no puede representar otro conteo físico.");

        var matchingCount = await inventoryRepository.AdjustInventoryAsync(new InventoryAdjustmentRequest(Guid.NewGuid(), product.Id, warehouse.Id,
            0, null, loss.Id, "Conteo físico sin diferencia", CountedQuantity: 8), user.Id);
        Assert.AreEqual(0, matchingCount.QuantityDelta);
        Assert.IsNull(matchingCount.JournalEntryNumber, "Un conteo sin diferencia no publica asiento.");
        var positiveCount = await inventoryRepository.AdjustInventoryAsync(new InventoryAdjustmentRequest(Guid.NewGuid(), product.Id, warehouse.Id,
            0, null, gain.Id, "Conteo físico: diez unidades encontradas", CountedQuantity: 10), user.Id);
        Assert.AreEqual(2, positiveCount.QuantityDelta);
        Assert.AreEqual(26.1538m, positiveCount.UnitCost, "El conteo positivo usa el costo promedio vigente.");
        Assert.AreEqual(52.31m, positiveCount.ValuationAmount);

        await using var verify = new StoreDbContext(options);
        verify.CurrentTenantId = tenant.Id;
        Assert.AreEqual(5, await verify.InventoryAdjustments.CountAsync());
        Assert.AreEqual(4, await verify.InventoryMovements.CountAsync(x => x.Type == InventoryMovementType.StockAdjustment));
        var valuedAdjustments = await verify.InventoryMovements.Where(x => x.Type == InventoryMovementType.StockAdjustment).ToListAsync();
        var adjustmentDocuments = await verify.InventoryAdjustments.ToListAsync();
        foreach (var valued in valuedAdjustments)
        {
            var document = adjustmentDocuments.Single(x => x.Id == valued.SourceDocumentId);
            Assert.AreEqual(document.UnitCost, valued.UnitCostSnapshot);
            Assert.AreEqual(document.ValuationAmount, valued.ValuationAmountSnapshot);
        }
        Assert.AreEqual(10, (await verify.WarehouseStocks.SingleAsync(x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id)).Quantity);
        var persistedProduct = await verify.Products.SingleAsync(x => x.Id == product.Id);
        Assert.AreEqual(10, persistedProduct.StockOnHand);
        Assert.AreEqual(26.1538m, persistedProduct.UnitCost);
        var entries = await verify.JournalEntries.Include(x => x.Lines).Where(x => x.SourceType == "INVENTORYADJUSTMENT").ToListAsync();
        Assert.AreEqual(4, entries.Count);
        Assert.IsTrue(entries.All(x => x.Lines.Sum(y => y.Debit) == x.Lines.Sum(y => y.Credit)));
        Assert.AreEqual(273.08m, entries.Sum(x => x.TotalDebit));
        Assert.AreEqual(52.31m, entries.Single(x => x.SourceId == decrease.Id).TotalDebit);
        Assert.AreEqual(78.46m, entries.Single(x => x.SourceId == counted.Id).TotalDebit);
        Assert.AreEqual(52.31m, entries.Single(x => x.SourceId == positiveCount.Id).TotalDebit);
    }

    [TestMethod]
    public async Task AcceptedSalesQuote_ConvertsAtomicallyToCreditSaleAndReplayDoesNotDoubleInventory()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var tenant = new Tenant("Empresa cotizaciones", "quote-it", "quote-it@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Vendedor de prueba",
            UserName = "quote-it@example.test", NormalizedUserName = "QUOTE-IT@EXAMPLE.TEST",
            Email = "quote-it@example.test", NormalizedEmail = "QUOTE-IT@EXAMPLE.TEST",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var quoteRoleId = Guid.NewGuid();
        var quoteRoleName = TenantRoleIdentity.CustomRoleName(tenant.Id, quoteRoleId);
        var customer = new Customer(tenant.Id, "Cliente", "Cotización", "customer-quote@example.test", "8095550104");
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var register = new PosRegister(tenant.Id, "MAIN", "Caja principal", warehouse.Id);
        var product = new Product(tenant.Id, "QUOTE-ITEM", "Artículo cotizado", "Pruebas", 100m, 10, initialUnitCost: 25m);
        var transferAccount = new ChartAccount(tenant.Id, "1010", "Banco", AccountType.Asset);
        var transferMethod = new TenantPaymentMethod(tenant.Id, "transfer", "Transferencia", PaymentMethodType.Transfer,
            ledgerAccountId: transferAccount.Id);
        var accounts = new[]
        {
            new ChartAccount(tenant.Id, "1100", "Cuentas por cobrar", AccountType.Asset),
            new ChartAccount(tenant.Id, "1200", "Inventario", AccountType.Asset),
            new ChartAccount(tenant.Id, "2100", "Impuesto por pagar", AccountType.Liability),
            new ChartAccount(tenant.Id, "4000", "Ventas", AccountType.Revenue),
            new ChartAccount(tenant.Id, "5000", "Costo de ventas", AccountType.Expense),
            transferAccount
        };
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant); db.Users.Add(user); db.Roles.Add(new IdentityRole<Guid> { Id = quoteRoleId, Name = quoteRoleName, NormalizedName = quoteRoleName.ToUpperInvariant() });
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = quoteRoleId });
            db.RoleClaims.AddRange(
                new IdentityRoleClaim<Guid> { RoleId = quoteRoleId, ClaimType = TenantRoleIdentity.ActiveClaimType, ClaimValue = "true" },
                new IdentityRoleClaim<Guid> { RoleId = quoteRoleId, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.SalesQuotesManage });
            db.Customers.Add(customer); db.Warehouses.Add(warehouse);
            db.PosRegisters.Add(register); db.Products.Add(product); db.WarehouseStocks.Add(new WarehouseStock(tenant.Id, warehouse.Id, product.Id, 10));
            db.TenantPaymentMethods.Add(transferMethod);
            db.ChartAccounts.AddRange(accounts);
            await db.SaveChangesAsync();
        }

        var clock = new FixedClock(today);
        var context = new PurchaseTestTenantContext(tenant.Id, user.Id);
        var factory = new PurchaseTestContextFactory(options);
        var access = new TenantAccessGuard(factory, clock);
        var store = new EfSalesRepository(factory, context, access, clock);
        var receivables = new EfReceivablesRepository(factory, context, access, clock);
        var quotes = new EfSalesQuoteRepository(factory, context, access, store);
        var quote = await quotes.CreateAsync(new CreateSalesQuoteRequest(customer.Id, today.AddDays(15), "Precio válido por quince días",
            [new SalesQuoteLineRequest(product.Id, 2, 90m)]), today);
        var quotePage = await quotes.GetPageAsync("Cliente Cotización", SalesQuoteStatus.Draft, page: 1, pageSize: 25);
        Assert.AreEqual(1, await quotes.CountAsync("Cliente Cotización", SalesQuoteStatus.Draft));
        Assert.AreEqual(quote.Id, quotePage.Single().Id);
        Assert.AreEqual(quote.Number, (await quotes.GetByIdAsync(quote.Id))?.Number);
        Assert.IsNull(await quotes.GetByIdAsync(Guid.NewGuid()), "La consulta de impresión no debe filtrar documentos inexistentes de otro ámbito.");
        Assert.AreEqual(SalesQuoteStatus.Draft, quote.Status);
        Assert.AreEqual(212.40m, quote.Total);
        quote = await quotes.MarkSentAsync(quote.Id, new SalesQuoteStatusRequest(quote.Revision), today);
        quote = await quotes.AcceptAsync(quote.Id, new SalesQuoteStatusRequest(quote.Revision), today);

        await using (var update = new StoreDbContext(options))
        {
            update.CurrentTenantId = tenant.Id;
            var changedTenant = await update.Tenants.SingleAsync(x => x.Id == tenant.Id);
            changedTenant.UpdateBusinessSettings(changedTenant.TimeZoneId, changedTenant.CurrencyCode, .20m);
            var changedProduct = await update.Products.SingleAsync(x => x.Id == product.Id);
            changedProduct.UpdateCatalog(product.Sku, product.Name, product.Category, 120m, product.Barcode, product.TaxRateOverride, product.TaxProfileId);
            await update.SaveChangesAsync();
        }

        var convertRequest = new ConvertSalesQuoteRequest(quote.Revision, register.Code, today.AddDays(30));
        var sale = await quotes.ConvertAsync(quote.Id, user.Id, convertRequest);
        var replay = await quotes.ConvertAsync(quote.Id, user.Id, convertRequest);
        Assert.AreEqual(sale.Id, replay.Id, "Repetir una conversión devuelve la misma venta.");
        Assert.AreEqual(PaymentMethod.Credit, sale.PaymentMethod);
        Assert.AreEqual(212.40m, sale.Total);
        Assert.AreEqual(212.40m, sale.BalanceDue);
        Assert.AreEqual(90m, sale.Lines.Single().UnitPrice, "La conversión conserva el precio cotizado aunque cambie el precio del catálogo.");
        Assert.AreEqual(.18m, sale.Lines.Single().TaxRate, "La conversión conserva el impuesto cotizado aunque cambie la tasa general.");
        var receivablesPage = await receivables.GetOpenReceivablesPageAsync(today, page: 1, pageSize: 25);
        Assert.AreEqual(1, receivablesPage.Summary.OpenInvoices);
        Assert.AreEqual(212.40m, receivablesPage.Summary.TotalBalance);
        Assert.AreEqual(1, receivablesPage.Summary.Bands.Single(x => x.Bucket == "Vigente").Count);
        Assert.AreEqual(sale.Id, receivablesPage.Items.Single().SaleId);

        var receiptRequest = new CustomerReceiptRequest(Guid.NewGuid(), 50m, transferMethod.Id, "TR-REC-IT-001");
        await Assert.ThrowsExactlyAsync<DomainException>(() => receivables.RecordCustomerReceiptAsync(sale.Id, user.Id, receiptRequest),
            "SalesQuotesManage no debe conceder por sí solo permiso para registrar abonos.");
        await using (var grant = new StoreDbContext(options))
        {
            grant.RoleClaims.Add(new IdentityRoleClaim<Guid>
            {
                RoleId = quoteRoleId,
                ClaimType = TenantPermissions.ClaimType,
                ClaimValue = TenantPermissions.ReceivablesManage
            });
            await grant.SaveChangesAsync();
        }
        sale = await receivables.RecordCustomerReceiptAsync(sale.Id, user.Id, receiptRequest);
        Assert.AreEqual(162.40m, sale.BalanceDue, "El abono reduce el saldo de la factura a crédito.");
        var receiptReplay = await receivables.RecordCustomerReceiptAsync(sale.Id, user.Id, receiptRequest);
        Assert.AreEqual(162.40m, receiptReplay.BalanceDue, "Repetir la clave no duplica el abono.");
        var updatedReceivables = await receivables.GetOpenReceivablesPageAsync(today, page: 1, pageSize: 25);
        Assert.AreEqual(162.40m, updatedReceivables.Summary.TotalBalance);
        Assert.AreEqual(1, updatedReceivables.Items.Count);

        await using var verify = new StoreDbContext(options);
        verify.CurrentTenantId = tenant.Id;
        var persistedQuote = await verify.SalesQuotes.SingleAsync(x => x.Id == quote.Id);
        Assert.AreEqual(SalesQuoteStatus.Converted, persistedQuote.Status);
        Assert.AreEqual(sale.Id, persistedQuote.ConvertedSaleId);
        Assert.AreEqual(8, (await verify.WarehouseStocks.SingleAsync(x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id)).Quantity);
        Assert.AreEqual(1, await verify.Sales.CountAsync(x => x.SalesQuoteId == quote.Id));
        Assert.AreEqual(1, await verify.InventoryMovements.CountAsync(x => x.Reference == sale.Number));
        var valuedSale = await verify.InventoryMovements.SingleAsync(x => x.Reference == sale.Number);
        Assert.AreEqual(sale.Id, valuedSale.SourceDocumentId);
        Assert.AreEqual(sale.Lines.Single().CostTotal, valuedSale.ValuationAmountSnapshot);
        var entry = await verify.JournalEntries.Include(x => x.Lines).SingleAsync(x => x.SourceType == "SALE" && x.SourceId == sale.Id);
        Assert.AreEqual(today, entry.EntryDate, "La venta se contabiliza en la fecha local definida para la empresa.");
        Assert.AreEqual(entry.Lines.Sum(x => x.Debit), entry.Lines.Sum(x => x.Credit));
        var receiptEntry = await verify.JournalEntries.Include(x => x.Lines).SingleAsync(x => x.SourceType == "CUSTOMERRECEIPT");
        Assert.AreEqual(50m, receiptEntry.Lines.Sum(x => x.Debit));
        Assert.AreEqual(50m, receiptEntry.Lines.Sum(x => x.Credit));
        Assert.AreEqual(1, await verify.CustomerReceipts.CountAsync(x => x.SaleId == sale.Id), "El reintento conserva un solo recibo persistido.");
    }

    [TestMethod]
    public async Task ProductTaxProfile_IsAppliedByPosAndHistoricalSaleKeepsRateSnapshot()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var tenant = new Tenant("Empresa POS impuestos", "tax-pos-it", "tax-pos-it@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Cajero de prueba",
            UserName = "tax-pos-it@example.test", NormalizedUserName = "TAX-POS-IT@EXAMPLE.TEST",
            Email = "tax-pos-it@example.test", NormalizedEmail = "TAX-POS-IT@EXAMPLE.TEST", EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var cashier = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Cajero sin permiso de descuento",
            UserName = "tax-pos-cashier-it@example.test", NormalizedUserName = "TAX-POS-CASHIER-IT@EXAMPLE.TEST",
            Email = "tax-pos-cashier-it@example.test", NormalizedEmail = "TAX-POS-CASHIER-IT@EXAMPLE.TEST", EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var unassignedCashier = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Cajero no asignado a la terminal",
            UserName = "tax-pos-unassigned-it@example.test", NormalizedUserName = "TAX-POS-UNASSIGNED-IT@EXAMPLE.TEST",
            Email = "tax-pos-unassigned-it@example.test", NormalizedEmail = "TAX-POS-UNASSIGNED-IT@EXAMPLE.TEST", EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var customActor = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador personalizado",
            UserName = "tax-pos-custom-actor@example.test", NormalizedUserName = "TAX-POS-CUSTOM-ACTOR@EXAMPLE.TEST",
            Email = "tax-pos-custom-actor@example.test", NormalizedEmail = "TAX-POS-CUSTOM-ACTOR@EXAMPLE.TEST", EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var customSeller = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Vendedor personalizado",
            UserName = "tax-pos-custom-seller@example.test", NormalizedUserName = "TAX-POS-CUSTOM-SELLER@EXAMPLE.TEST",
            Email = "tax-pos-custom-seller@example.test", NormalizedEmail = "TAX-POS-CUSTOM-SELLER@EXAMPLE.TEST", EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var unconfirmedSeller = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Vendedor sin confirmar",
            UserName = "tax-pos-unconfirmed-seller@example.test", NormalizedUserName = "TAX-POS-UNCONFIRMED-SELLER@EXAMPLE.TEST",
            Email = "tax-pos-unconfirmed-seller@example.test", NormalizedEmail = "TAX-POS-UNCONFIRMED-SELLER@EXAMPLE.TEST",
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var otherTenant = new Tenant("Otra empresa POS", $"tax-pos-other-{Guid.NewGuid():N}", $"tax-pos-other-{Guid.NewGuid():N}@example.test", "America/Santo_Domingo");
        var crossTenantSeller = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = otherTenant.Id, DisplayName = "Vendedor de otra empresa",
            UserName = "tax-pos-cross-tenant@example.test", NormalizedUserName = "TAX-POS-CROSS-TENANT@EXAMPLE.TEST",
            Email = "tax-pos-cross-tenant@example.test", NormalizedEmail = "TAX-POS-CROSS-TENANT@EXAMPLE.TEST", EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var managerRole = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = AppRoles.Manager, NormalizedName = AppRoles.Manager.ToUpperInvariant() };
        var cashierRole = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = AppRoles.Cashier, NormalizedName = AppRoles.Cashier.ToUpperInvariant() };
        var customRoleId = Guid.NewGuid();
        var customRoleName = TenantRoleIdentity.CustomRoleName(tenant.Id, customRoleId);
        var customRole = new IdentityRole<Guid> { Id = customRoleId, Name = customRoleName, NormalizedName = customRoleName.ToUpperInvariant() };
        var profile = new TaxProfile(tenant.Id, "TAX-REDUCED", "Tasa reducida", .10m);
        var salesNcfSequence = new NcfSequence(tenant.Id, "B02", 1000, 1005, date.AddDays(60));
        var creditNcfSequence = new NcfSequence(tenant.Id, "B04", 2000, 2005, date.AddDays(60));
        var costCenter = new CostCenter(tenant.Id, "SUCURSAL-01", "Sucursal principal");
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var product = new Product(tenant.Id, "TAX-ITEM", "Artículo gravado", "Pruebas", 100m, 10, initialUnitCost: 20m, taxProfileId: profile.Id);
        var creditPriceList = new PriceList(tenant.Id, "Crédito corporativo");
        var creditProductPrice = new ProductPrice(tenant.Id, creditPriceList.Id, product.Id, 120m);
        var statementCustomer = new OJunnySyS.Domain.Customers.Customer(tenant.Id, "Cliente", "Reembolso", "refund-flow@example.test", "8095550199");
        var register = new PosRegister(tenant.Id, "MAIN", "Caja principal", warehouse.Id, defaultCostCenterId: costCenter.Id);
        register.SetReceiptDetails("Sucursal Norte", "132456789", "809-555-0101", "Av. Norte 123", "Gracias por visitarnos", "Vuelve pronto", register.Revision);
        register.SetReceiptLayout(new PosReceiptLayout(58, "minimal", true, "compact", 11, 1, 1, false, true, true, false, true), register.Revision);
        register.SetAuthorizedUsers([user.Id, cashier.Id, customActor.Id], register.Revision);
        var cashSession = new CashSession(tenant.Id, register.Code, 500m, user.Id);
        var accounts = new[]
        {
            new ChartAccount(tenant.Id, "1000", "Caja", AccountType.Asset),
            new ChartAccount(tenant.Id, "1010", "Banco adquirente", AccountType.Asset),
            new ChartAccount(tenant.Id, "1100", "Cuentas por cobrar", AccountType.Asset),
            new ChartAccount(tenant.Id, "1200", "Inventario", AccountType.Asset),
            new ChartAccount(tenant.Id, "2100", "Impuesto por pagar", AccountType.Liability),
            new ChartAccount(tenant.Id, "4000", "Ventas", AccountType.Revenue),
            new ChartAccount(tenant.Id, "5000", "Costo de ventas", AccountType.Expense)
        };
        var cash = new TenantPaymentMethod(tenant.Id, "cash", "Efectivo", PaymentMethodType.Cash, ledgerAccountId: accounts[0].Id);
        var card = new TenantPaymentMethod(tenant.Id, "card", "Tarjeta", PaymentMethodType.Card);
        register.SetDefaultPaymentMethod(card.Id, register.Revision);
        var bank = new OJunnySyS.Domain.Banking.BankAccount(tenant.Id, "Banco POS", "Banco de prueba", "1234", "DOP", accounts[1].Id);
        register.SetPaymentDestinations([(card.Id, bank.Id)], register.Revision);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.AddRange(tenant, otherTenant); db.Users.AddRange(user, cashier, unassignedCashier, customActor, customSeller, unconfirmedSeller, crossTenantSeller); db.Roles.AddRange(managerRole, cashierRole, customRole);
            db.UserRoles.AddRange(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = managerRole.Id },
                new IdentityUserRole<Guid> { UserId = cashier.Id, RoleId = cashierRole.Id },
                new IdentityUserRole<Guid> { UserId = unassignedCashier.Id, RoleId = cashierRole.Id },
                new IdentityUserRole<Guid> { UserId = customActor.Id, RoleId = customRole.Id },
                new IdentityUserRole<Guid> { UserId = customSeller.Id, RoleId = customRole.Id },
                new IdentityUserRole<Guid> { UserId = unconfirmedSeller.Id, RoleId = customRole.Id });
            db.RoleClaims.AddRange(
                new IdentityRoleClaim<Guid> { RoleId = managerRole.Id, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.PosUse },
                new IdentityRoleClaim<Guid> { RoleId = managerRole.Id, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.DiscountsApply },
                new IdentityRoleClaim<Guid> { RoleId = cashierRole.Id, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.PosUse },
                new IdentityRoleClaim<Guid> { RoleId = cashierRole.Id, ClaimType = TenantRoleIdentity.ActiveClaimType, ClaimValue = "true" },
                new IdentityRoleClaim<Guid> { RoleId = customRole.Id, ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.PosUse },
                new IdentityRoleClaim<Guid> { RoleId = customRole.Id, ClaimType = TenantRoleIdentity.ActiveClaimType, ClaimValue = "true" });
            db.TaxProfiles.Add(profile); db.NcfSequences.AddRange(salesNcfSequence, creditNcfSequence); db.CostCenters.Add(costCenter); db.Warehouses.Add(warehouse);
            db.Products.Add(product); db.Customers.Add(statementCustomer); db.PriceLists.Add(creditPriceList); db.ProductPrices.Add(creditProductPrice); db.PosRegisters.Add(register); db.CashSessions.Add(cashSession);
            db.WarehouseStocks.Add(new WarehouseStock(tenant.Id, warehouse.Id, product.Id, 10));
            db.ChartAccounts.AddRange(accounts); db.TenantPaymentMethods.AddRange(cash, card); db.BankAccounts.Add(bank);
            await db.SaveChangesAsync();
        }

        // Sales capture their real UTC creation timestamp; keep accounting conversion on the
        // same simulated business day even when the integration test crosses UTC midnight.
        var clock = new FixedClock(date, freezeBusinessDate: true);
        var tenantContext = new PurchaseTestTenantContext(tenant.Id, user.Id);
        var factory = new PurchaseTestContextFactory(options);
        var repository = new EfSalesRepository(factory, tenantContext, new TenantAccessGuard(factory, clock), clock);
        var checkoutKey = Guid.NewGuid();
        var discountedRequest = new CheckoutRequest(statementCustomer.Id, PaymentMethod.Cash,
            [new CheckoutLine(product.Id, 1, 10m)], checkoutKey, register.Code, FiscalNcfType: "B02");
        var first = await repository.CheckoutAsync(discountedRequest, user.Id);
        Assert.AreEqual("V-MAIN-000001", first.Number, "La venta consume la secuencia configurada en el terminal.");
        Assert.AreEqual(10m, first.DiscountAmount);
        Assert.AreEqual(90m, first.Subtotal);
        Assert.AreEqual(9m, first.TaxAmount);
        Assert.AreEqual(99m, first.Total);
        Assert.AreEqual(.10m, first.Lines.Single().TaxRate);
        Assert.AreEqual(10m, first.Lines.Single().DiscountAmount);
        Assert.AreEqual("B0200001000", first.FiscalNcf, "El POS consume el próximo folio autorizado en el cobro transaccional.");
        Assert.AreEqual(first.Id, (await repository.CheckoutAsync(discountedRequest, user.Id)).Id, "El reintento conserva un solo cobro descontado.");
        var unauthorizedCheckoutRejected = false;
        tenantContext.SetUser(unassignedCashier.Id);
        try
        {
            await repository.CheckoutAsync(new CheckoutRequest(null, PaymentMethod.Cash,
                [new CheckoutLine(product.Id, 1)], Guid.NewGuid(), register.Code), unassignedCashier.Id);
        }
        catch (DomainException ex) { unauthorizedCheckoutRejected = ex.Message.Contains("no está habilitado", StringComparison.OrdinalIgnoreCase); }
        tenantContext.SetUser(user.Id);
        Assert.IsTrue(unauthorizedCheckoutRejected, "Un usuario no asignado a la terminal no puede cobrar aunque invoque directamente el repositorio.");
        var changedDiscountReplayRejected = false;
        try
        {
            await repository.CheckoutAsync(discountedRequest with { Lines = [new CheckoutLine(product.Id, 1, 5m)] }, user.Id);
        }
        catch (DomainException) { changedDiscountReplayRejected = true; }
        Assert.IsTrue(changedDiscountReplayRejected, "La clave de idempotencia incluye el descuento autorizado.");
        var cashierDiscountRejected = false;
        tenantContext.SetUser(cashier.Id);
        try
        {
            await repository.CheckoutAsync(discountedRequest with { IdempotencyKey = Guid.NewGuid() }, cashier.Id);
        }
        catch (DomainException) { cashierDiscountRejected = true; }
        tenantContext.SetUser(user.Id);
        Assert.IsTrue(cashierDiscountRejected, "Un cajero sin rol de gerencia no puede autorizar descuentos desde el servidor.");

        var profileRepository = new EfTaxProfileRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));
        await profileRepository.UpdateAsync(profile.Id, new UpdateTaxProfileRequest("Tasa reducida actualizada", .05m, profile.Revision));
        var terminalRepository = new EfPosRegisterRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));
        Assert.AreEqual(card.Id, (await terminalRepository.GetRegistersAsync(includeInactive: false)).Single().DefaultPaymentMethodId,
            "El terminal conserva el método predeterminado al recuperar la configuración multiempresa.");
        var methodRepository = new EfPosPaymentMethodRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));
        var defaultMethodCannotBeDisabled = false;
        try { await methodRepository.SetActiveAsync(card.Id, new SetPaymentMethodActiveRequest(false, card.Revision)); }
        catch (DomainException ex) { defaultMethodCannotBeDisabled = ex.Message.Contains("predeterminado", StringComparison.OrdinalIgnoreCase); }
        Assert.IsTrue(defaultMethodCannotBeDisabled, "No se puede desactivar un método predeterminado hasta reasignar las cajas que lo usan.");
        var second = await repository.CheckoutAsync(new CheckoutRequest(null, PaymentMethod.Cash,
            [new CheckoutLine(product.Id, 1)], Guid.NewGuid(), register.Code), user.Id);
        Assert.AreEqual("V-MAIN-000002", second.Number);
        Assert.AreEqual(5m, second.TaxAmount);

        var returnRequest = new CreateSaleReturnRequest(Guid.NewGuid(),
            [new SaleReturnLineRequest(first.Lines.Single().Id, 1)], cash.Id, register.Code);
        var returned = await repository.ReturnSaleAsync(first.Id, user.Id, returnRequest);
        Assert.AreEqual("NC-MAIN-000001", returned.Returns.Single().Number, "La devolución usa su serie independiente del terminal.");
        Assert.AreEqual(1, returned.Returns.Count);
        Assert.AreEqual(90m, returned.Returns.Single().Subtotal, "La nota conserva la base neta de la venta histórica.");
        Assert.AreEqual(9m, returned.Returns.Single().TaxAmount, "La nota revierte el impuesto histórico, aunque cambie la tasa actual.");
        Assert.AreEqual(99m, returned.Returns.Single().RefundAmount);
        Assert.AreEqual(10m, returned.Returns.Single().Lines.Single().DiscountAmount);
        Assert.AreEqual("B0400002000", returned.Returns.Single().FiscalNcf, "La devolución usa su secuencia de nota de crédito.");
        Assert.AreEqual(first.FiscalNcf, returned.Returns.Single().ModifiedFiscalNcf, "La nota de crédito referencia el comprobante original.");
        var replayedReturn = await repository.ReturnSaleAsync(first.Id, user.Id, returnRequest);
        Assert.AreEqual(1, replayedReturn.Returns.Count, "Repetir la devolución no duplica la nota ni el reembolso.");
        var customerRepository = new EfCustomerRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));
        var statementData = await customerRepository.GetCustomerStatementDataAsync(statementCustomer.Id,
            DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var statementToday = DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime);
        var statement = CustomerStatementBuilder.Build(statementCustomer.Id, statementCustomer.FullName, statementToday.AddDays(-1), statementToday.AddDays(1), statementData);
        Assert.AreEqual(0m, statement.ClosingBalance, "El cobro y reembolso de la venta real concilian sin crédito ficticio.");
        Assert.AreEqual(99m, statement.Invoiced); Assert.AreEqual(99m, statement.Collected);
        Assert.AreEqual(99m, statement.Credited); Assert.AreEqual(99m, statement.Refunded);

        var parkedRepository = new EfParkedSaleRepository(factory, tenantContext, new TenantAccessGuard(factory, clock), clock);
        tenantContext.SetUser(customActor.Id);
        var parkRequest = new ParkSaleRequest(Guid.NewGuid(), register.Code, null, customSeller.Id,
            [new ParkedSaleLineRequest(product.Id, 1)], IntentSchemaVersion: 1, PaymentMethod: PaymentMethod.Cash);
        await using var beforeParking = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        var journalCountBeforeParking = await beforeParking.JournalEntries.CountAsync();
        var salesCountBeforeParking = await beforeParking.Sales.CountAsync();
        var ncfNextBeforeParking = (await beforeParking.NcfSequences.SingleAsync(x => x.Id == salesNcfSequence.Id)).NextNumber;
        tenantContext.SetUser(customActor.Id);
        var parkedSale = await parkedRepository.ParkSaleAsync(parkRequest, customActor.Id);
        Assert.AreEqual(customSeller.Id, parkedSale.SellerUserId, "Un rol personalizado activo con permiso POS puede operar como vendedor.");
        Assert.AreEqual(9, await GetWarehouseQuantityAsync(options, tenant.Id, warehouse.Id, product.Id), "Guardar una venta en espera no reserva ni consume inventario.");
        await using var afterParking = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(journalCountBeforeParking, await afterParking.JournalEntries.CountAsync(), "Aparcar no crea asiento contable.");
        Assert.AreEqual(salesCountBeforeParking, await afterParking.Sales.CountAsync(), "Aparcar no emite una factura.");
        Assert.AreEqual(ncfNextBeforeParking, (await afterParking.NcfSequences.SingleAsync(x => x.Id == salesNcfSequence.Id)).NextNumber,
            "Aparcar no consume un NCF.");
        Assert.AreEqual(parkedSale.Id, (await parkedRepository.ParkSaleAsync(parkRequest, customActor.Id)).Id, "El reintento de guardado no crea otra venta en espera.");
        var identityServices = new ServiceCollection();
        identityServices.AddLogging();
        identityServices.AddDbContext<StoreDbContext>(builder => builder.UseMySQL(connectionString!));
        identityServices.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<StoreDbContext>();
        using var identityProvider = identityServices.BuildServiceProvider();
        await using var identityScope = identityProvider.CreateAsyncScope();
        var identityDb = identityScope.ServiceProvider.GetRequiredService<StoreDbContext>();
        identityDb.CurrentTenantId = tenant.Id;
        identityDb.CurrentUserId = customActor.Id;
        var sellerSelector = new EfTenantUserRepository(identityDb,
            identityScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            identityScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>(),
            tenantContext, new TenantAccessGuard(factory, clock));
        var selectedSellerIds = (await sellerSelector.GetActiveSalespeopleAsync()).Select(x => x.Id).ToArray();
        CollectionAssert.Contains(selectedSellerIds, customSeller.Id, "El vendedor personalizado activo aparece en el selector que usa la pantalla POS.");
        CollectionAssert.DoesNotContain(selectedSellerIds, unconfirmedSeller.Id, "El selector no muestra vendedores sin confirmar.");
        CollectionAssert.DoesNotContain(selectedSellerIds, crossTenantSeller.Id, "El selector no muestra usuarios de otra empresa.");
        foreach (var invalidSellerId in new[] { unconfirmedSeller.Id, crossTenantSeller.Id })
        {
            var sellerRejected = false;
            try { await parkedRepository.ParkSaleAsync(parkRequest with { IdempotencyKey = Guid.NewGuid(), SellerUserId = invalidSellerId }, customActor.Id); }
            catch (DomainException) { sellerRejected = true; }
            Assert.IsTrue(sellerRejected, "El guardado rechaza vendedores sin confirmar o pertenecientes a otra empresa.");
        }
        tenantContext.SetUser(unconfirmedSeller.Id);
        var unconfirmedActorRejected = false;
        try { await parkedRepository.ParkSaleAsync(parkRequest with { IdempotencyKey = Guid.NewGuid() }, unconfirmedSeller.Id); }
        catch (TenantAccessException) { unconfirmedActorRejected = true; }
        Assert.IsTrue(unconfirmedActorRejected, "Un usuario no confirmado no puede guardar ventas en espera aunque conserve una membresía POS.");
        tenantContext.SetUser(crossTenantSeller.Id);
        var foreignActorRejected = false;
        try { await parkedRepository.ParkSaleAsync(parkRequest with { IdempotencyKey = Guid.NewGuid() }, crossTenantSeller.Id); }
        catch (TenantAccessException) { foreignActorRejected = true; }
        Assert.IsTrue(foreignActorRejected, "Un usuario de otra empresa no puede operar el POS del tenant activo.");
        tenantContext.SetUser(customActor.Id);
        var parkedCheckout = new CheckoutRequest(null, PaymentMethod.Cash, [new CheckoutLine(product.Id, 1, ExpectedUnitPrice: 100m, ExpectedTaxRate: .05m)], Guid.NewGuid(), register.Code,
            SellerUserId: customSeller.Id, ParkedSaleId: parkedSale.Id);
        var completedParkedSale = await repository.CheckoutAsync(parkedCheckout, customActor.Id);
        Assert.AreEqual(parkedSale.Id, completedParkedSale.ParkedSaleId);
        Assert.AreEqual(completedParkedSale.Id, (await repository.CheckoutAsync(parkedCheckout, customActor.Id)).Id,
            "El reintento del cobro retomado devuelve la misma venta.");
        var secondConversionRejected = false;
        try
        {
            await repository.CheckoutAsync(parkedCheckout with { IdempotencyKey = Guid.NewGuid() }, customActor.Id);
        }
        catch (DomainException) { secondConversionRejected = true; }
        Assert.IsTrue(secondConversionRejected, "La misma venta en espera no se puede cobrar dos veces con claves diferentes.");
        Assert.AreEqual(0, (await parkedRepository.GetParkedSalesAsync(register.Code)).Count,
            "Una venta cobrada sale de la lista de pendientes.");

        var creditDueDate = date.AddDays(30);
        var creditParkRequest = new ParkSaleRequest(Guid.NewGuid(), register.Code, statementCustomer.Id, customSeller.Id,
            [new ParkedSaleLineRequest(product.Id, 1)], IntentSchemaVersion: 1, PaymentMethod: PaymentMethod.Credit,
            DueDate: creditDueDate, PriceListId: creditPriceList.Id, FiscalNcfType: "B02");
        await using var beforeCreditPark = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        var creditSaleCountBeforePark = await beforeCreditPark.Sales.CountAsync();
        var creditJournalCountBeforePark = await beforeCreditPark.JournalEntries.CountAsync();
        var creditStockBeforePark = await GetWarehouseQuantityAsync(options, tenant.Id, warehouse.Id, product.Id);
        var creditNcfBeforePark = (await beforeCreditPark.NcfSequences.SingleAsync(x => x.Id == salesNcfSequence.Id)).NextNumber;
        var parkedCredit = await parkedRepository.ParkSaleAsync(creditParkRequest, customActor.Id);
        Assert.AreEqual(PaymentMethod.Credit, parkedCredit.PaymentMethod);
        Assert.AreEqual(creditDueDate, parkedCredit.DueDate);
        Assert.AreEqual("B02", parkedCredit.FiscalNcfType);
        Assert.AreEqual(120m, parkedCredit.Lines.Single().UnitPriceSnapshot);
        Assert.AreEqual(.05m, parkedCredit.Lines.Single().TaxRateSnapshot);
        Assert.AreEqual(126m, parkedCredit.EstimatedTotal);
        await using var afterCreditPark = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(creditSaleCountBeforePark, await afterCreditPark.Sales.CountAsync(), "Aparcar crédito no emite factura.");
        Assert.AreEqual(creditJournalCountBeforePark, await afterCreditPark.JournalEntries.CountAsync(), "Aparcar crédito no registra asiento.");
        Assert.AreEqual(creditStockBeforePark, await GetWarehouseQuantityAsync(options, tenant.Id, warehouse.Id, product.Id), "Aparcar crédito no reduce inventario.");
        Assert.AreEqual(creditNcfBeforePark, (await afterCreditPark.NcfSequences.SingleAsync(x => x.Id == salesNcfSequence.Id)).NextNumber, "Aparcar crédito no consume NCF.");

        long reviewedPriceListRevision;
        await using (var pricingEdit = new StoreDbContext(options))
        {
            pricingEdit.CurrentTenantId = tenant.Id;
            var savedList = await pricingEdit.PriceLists.SingleAsync(x => x.Id == creditPriceList.Id);
            var savedPrice = await pricingEdit.ProductPrices.SingleAsync(x => x.PriceListId == creditPriceList.Id && x.ProductId == product.Id);
            savedPrice.SetUnitPrice(125m); savedList.Touch(savedList.Revision);
            await pricingEdit.SaveChangesAsync(); reviewedPriceListRevision = savedList.Revision;
        }
        CheckoutRequest BuildCreditCheckout(decimal acceptedPrice, long acceptedRevision) => new(statementCustomer.Id, PaymentMethod.Credit,
            [new CheckoutLine(product.Id, 1, ExpectedUnitPrice: acceptedPrice, ExpectedTaxRate: .05m)], Guid.NewGuid(), register.Code, Payments: [],
            SellerUserId: customSeller.Id, DueDate: creditDueDate, ParkedSaleId: parkedCredit.Id, PriceListId: creditPriceList.Id,
            FiscalNcfType: "B02", ExpectedPriceListRevision: acceptedRevision);
        await using (var secondPriceEdit = new StoreDbContext(options))
        {
            secondPriceEdit.CurrentTenantId = tenant.Id;
            var savedList = await secondPriceEdit.PriceLists.SingleAsync(x => x.Id == creditPriceList.Id);
            var savedPrice = await secondPriceEdit.ProductPrices.SingleAsync(x => x.PriceListId == creditPriceList.Id && x.ProductId == product.Id);
            savedPrice.SetUnitPrice(130m); savedList.Touch(savedList.Revision);
            await secondPriceEdit.SaveChangesAsync();
        }
        var changedAfterReviewRejected = false;
        try { await repository.CheckoutAsync(BuildCreditCheckout(125m, reviewedPriceListRevision), customActor.Id); }
        catch (ConcurrencyConflictException) { changedAfterReviewRejected = true; }
        Assert.IsTrue(changedAfterReviewRejected, "El servidor rechaza un precio que cambió entre la revisión visible y el cobro.");
        await using (var afterRejectedCredit = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            Assert.AreEqual(creditStockBeforePark, await GetWarehouseQuantityAsync(options, tenant.Id, warehouse.Id, product.Id));
            Assert.AreEqual(creditNcfBeforePark, (await afterRejectedCredit.NcfSequences.SingleAsync(x => x.Id == salesNcfSequence.Id)).NextNumber);
            Assert.AreEqual(creditSaleCountBeforePark, await afterRejectedCredit.Sales.CountAsync());
            Assert.AreEqual(creditJournalCountBeforePark, await afterRejectedCredit.JournalEntries.CountAsync());
        }
        await using var currentPricing = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        var currentPriceListRevision = (await currentPricing.PriceLists.SingleAsync(x => x.Id == creditPriceList.Id)).Revision;
        var acceptedCreditRequest = BuildCreditCheckout(130m, currentPriceListRevision);
        var completedCredit = await repository.CheckoutAsync(acceptedCreditRequest, customActor.Id);
        Assert.AreEqual(PaymentMethod.Credit, completedCredit.PaymentMethod);
        Assert.AreEqual(creditDueDate, completedCredit.DueDate);
        Assert.AreEqual(130m, completedCredit.Lines.Single().UnitPrice);
        Assert.AreEqual(136.5m, completedCredit.Total);
        Assert.AreEqual("B0200001001", completedCredit.FiscalNcf);
        Assert.AreEqual(completedCredit.Id, (await repository.CheckoutAsync(acceptedCreditRequest, customActor.Id)).Id,
            "El reintento de venta a crédito no duplica factura, NCF ni asiento.");

        await using (var updateRoles = new StoreDbContext(options))
        {
            updateRoles.CurrentTenantId = tenant.Id;
            var activeClaim = await updateRoles.RoleClaims.SingleAsync(x => x.RoleId == customRole.Id && x.ClaimType == TenantRoleIdentity.ActiveClaimType);
            activeClaim.ClaimValue = "false";
            await updateRoles.SaveChangesAsync();
        }
        var inactiveRoleRejected = false;
        try { await parkedRepository.ParkSaleAsync(parkRequest with { IdempotencyKey = Guid.NewGuid() }, customActor.Id); }
        catch (TenantAccessException) { inactiveRoleRejected = true; }
        Assert.IsTrue(inactiveRoleRejected, "Un rol personalizado desactivado pierde el acceso aunque el token de la sesión siga abierto.");
        CollectionAssert.DoesNotContain((await sellerSelector.GetActiveSalespeopleAsync()).Select(x => x.Id).ToArray(), customSeller.Id,
            "El selector elimina un vendedor cuando su rol personalizado se desactiva.");
        var inactiveCheckoutRejected = false;
        try { await repository.CheckoutAsync(new CheckoutRequest(null, PaymentMethod.Cash, [new CheckoutLine(product.Id, 1)], Guid.NewGuid(), register.Code), customActor.Id); }
        catch (TenantAccessException) { inactiveCheckoutRejected = true; }
        Assert.IsTrue(inactiveCheckoutRejected, "El cobro vuelve a comprobar el permiso POS vigente en base de datos.");
        tenantContext.SetUser(user.Id);

        var cardSale = await repository.CheckoutAsync(new CheckoutRequest(null, PaymentMethod.Card,
            [new CheckoutLine(product.Id, 1)], Guid.NewGuid(), register.Code), user.Id);
        Assert.AreEqual("Banco POS", cardSale.Payments.Single().BankAccountName,
            "El destino configurado en la terminal queda como snapshot de pago.");
        var cardReceipt = await repository.GetSaleReceiptAsync(cardSale.Id);
        Assert.AreEqual(register.Code, cardReceipt?.RegisterCode, "El recibo identifica la terminal también cuando el cobro no usa efectivo.");
        Assert.AreEqual("Sucursal Norte", cardReceipt?.BranchPrintDetails?.LegalName);
        Assert.AreEqual("Gracias por visitarnos", cardReceipt?.BranchPrintDetails?.Header);
        Assert.AreEqual(58, cardReceipt?.BranchPrintDetails?.Layout?.PaperWidthMm);
        Assert.AreEqual("minimal", cardReceipt?.BranchPrintDetails?.Layout?.Design);
        Assert.AreEqual(false, cardReceipt?.BranchPrintDetails?.Layout?.ShowCustomer);

        await using var verify = new StoreDbContext(options);
        verify.CurrentTenantId = tenant.Id;
        var historicalSale = await verify.Sales.Include(x => x.Lines).SingleAsync(x => x.Id == first.Id);
        Assert.AreEqual(.10m, historicalSale.Lines.Single().TaxRate, "Cambiar el catálogo no modifica el impuesto de ventas pasadas.");
        Assert.AreEqual(1002, (await verify.NcfSequences.SingleAsync(x => x.Id == salesNcfSequence.Id)).NextNumber);
        Assert.AreEqual(2001, (await verify.NcfSequences.SingleAsync(x => x.Id == creditNcfSequence.Id)).NextNumber);
        Assert.AreEqual(6, (await verify.WarehouseStocks.SingleAsync(x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id)).Quantity,
            "La devolución repone su unidad y cada cobro (incluido el de tarjeta) consume inventario una vez.");
        var cardPayment = await verify.SalePayments.SingleAsync(x => x.SaleId == cardSale.Id);
        Assert.AreEqual(bank.Id, cardPayment.BankAccountId);
        Assert.AreEqual("Banco POS", cardPayment.BankAccountName);
        Assert.AreEqual(accounts[1].Id, cardPayment.LedgerAccountId);
        var cardJournal = await verify.JournalEntries.Include(x => x.Lines).SingleAsync(x => x.SourceType == "SALE" && x.SourceId == cardSale.Id);
        Assert.AreEqual(cardSale.Total, cardJournal.Lines.Single(x => x.AccountId == accounts[1].Id).Debit,
            "El asiento de tarjeta contabiliza el cobro en la cuenta bancaria asignada al terminal.");
        Assert.IsTrue(cardJournal.Lines.All(x => x.CostCenterId == costCenter.Id && x.CostCenterCode == costCenter.Code && x.CostCenterName == costCenter.Name),
            "Todas las líneas contables de la venta conservan el centro de costo predeterminado del terminal.");
        var persistedReturn = await verify.SaleReturns.Include(x => x.Lines).SingleAsync(x => x.IdempotencyKey == returnRequest.IdempotencyKey);
        Assert.AreEqual(1, await verify.CashMovements.CountAsync(x => x.SessionId == cashSession.Id && x.Kind == CashMovementKind.CashOut && x.Amount == 99m),
            "El reembolso se registra una sola vez como salida de caja.");
        Assert.AreEqual("G-MAIN-000001", (await verify.CashMovements.SingleAsync(x => x.SessionId == cashSession.Id && x.Amount == 99m)).Number,
            "El reembolso en efectivo consume la serie de gastos del terminal.");
        var returnJournal = await verify.JournalEntries.Include(x => x.Lines)
            .SingleAsync(x => x.SourceType == "SALERETURN" && x.SourceId == persistedReturn.Id);
        Assert.AreEqual(returnJournal.Lines.Sum(x => x.Debit), returnJournal.Lines.Sum(x => x.Credit), "El asiento de devolución queda cuadrado.");
        Assert.IsTrue(returnJournal.Lines.All(x => x.CostCenterId == costCenter.Id && x.CostCenterCode == costCenter.Code && x.CostCenterName == costCenter.Name),
            "La nota de crédito conserva el centro de costo de la venta original en cada línea.");
        Assert.AreEqual(90m, returnJournal.Lines.Single(x => x.AccountCode == "4000").Debit);
        Assert.AreEqual(9m, returnJournal.Lines.Single(x => x.AccountCode == "2100").Debit);
        Assert.AreEqual(99m, returnJournal.Lines.Single(x => x.AccountCode == "1000").Credit);
        var persistedParked = await verify.ParkedSales.SingleAsync(x => x.Id == parkedSale.Id);
        Assert.AreEqual(ParkedSaleStatus.Completed, persistedParked.Status);
        Assert.AreEqual(completedParkedSale.Id, persistedParked.ConvertedSaleId);

        var postedDates = await verify.JournalEntries.Where(x => x.SourceType == "SALE" || x.SourceType == "SALERETURN")
            .Select(x => x.EntryDate).Distinct().ToArrayAsync();
        CollectionAssert.AreEquivalent(new[] { date }, postedDates, "Todas las operaciones usan el día contable simulado.");
        var report = await new EfAccountingRepository(factory, tenantContext).GetCostCenterSalesAsync(date, date);
        var centerSummary = report.Centers.Single();
        Assert.AreEqual(costCenter.Id, centerSummary.CostCenterId);
        Assert.AreEqual(5, centerSummary.SalesCount, "El reporte cuenta las cinco ventas publicadas, sin contar la nota de crédito como venta nueva.");
        Assert.AreEqual(430m, centerSummary.Revenue, "El informe netea el ingreso de la devolución contra las ventas.");
        Assert.AreEqual(80m, centerSummary.CostOfGoods, "El informe netea el costo del inventario devuelto.");
        Assert.AreEqual(350m, centerSummary.GrossProfit);
        Assert.AreEqual(430m, report.TotalRevenue);
        Assert.AreEqual(80m, report.TotalCostOfGoods);
        Assert.AreEqual(350m, report.GrossProfit);
    }

    private static async Task<decimal> GetWarehouseQuantityAsync(DbContextOptions<StoreDbContext> options, Guid tenantId, Guid warehouseId, Guid productId)
    {
        await using var db = new StoreDbContext(options);
        db.CurrentTenantId = tenantId;
        return await db.WarehouseStocks.Where(x => x.WarehouseId == warehouseId && x.ProductId == productId).Select(x => x.Quantity).SingleAsync();
    }

    [TestMethod]
    public async Task PartialReceiptsAndSupplierPayments_PostBalancedEntriesAndUpdateInventoryAndPayables()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var tenant = new Tenant("Empresa de integración de compras", "purchase-it", "purchase-it@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Comprador de prueba",
            UserName = "purchase-it@example.test", NormalizedUserName = "PURCHASE-IT@EXAMPLE.TEST",
            Email = "purchase-it@example.test", NormalizedEmail = "PURCHASE-IT@EXAMPLE.TEST",
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var supplier = new Supplier(tenant.Id, "Proveedor de integración", "TEST-123", "supplier@example.test", "8095550100");
        var product = new Product(tenant.Id, "IT-ITEM", "Artículo de prueba", "Pruebas", 100m, 0, initialUnitCost: 0m);
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var accounts = new[]
        {
            new ChartAccount(tenant.Id, "1000", "Caja", AccountType.Asset),
            new ChartAccount(tenant.Id, "1010", "Banco", AccountType.Asset),
            new ChartAccount(tenant.Id, "1200", "Inventario", AccountType.Asset),
            new ChartAccount(tenant.Id, "1300", "Impuesto acreditable", AccountType.Asset),
            new ChartAccount(tenant.Id, "1210", "Créditos y anticipos a proveedores", AccountType.Asset),
            new ChartAccount(tenant.Id, "2000", "Cuentas por pagar", AccountType.Liability),
            new ChartAccount(tenant.Id, "2200", "Mercancía recibida pendiente de factura", AccountType.Liability),
            new ChartAccount(tenant.Id, "5090", "Diferencias en devoluciones de compra", AccountType.Expense)
        };
        var stock = new WarehouseStock(tenant.Id, warehouse.Id, product.Id, 0);
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant);
            db.Users.Add(user);
            db.Suppliers.Add(supplier);
            db.Products.Add(product);
            db.Warehouses.Add(warehouse);
            db.ChartAccounts.AddRange(accounts);
            db.WarehouseStocks.Add(stock);
            await db.SaveChangesAsync();
        }

        var clock = new FixedClock(date);
        var context = new PurchaseTestTenantContext(tenant.Id, user.Id);
        var factory = new PurchaseTestContextFactory(options);
        var repository = new EfSalesRepository(factory, context, new TenantAccessGuard(factory, clock), clock);
        var purchaseRepository = new EfPurchaseOrderRepository(factory, context, new TenantAccessGuard(factory, clock), clock, NullLogger<EfPurchaseOrderRepository>.Instance);
        var payablesRepository = new EfPayablesRepository(factory, context, new TenantAccessGuard(factory, clock), clock);
        var order = await purchaseRepository.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(supplier.Id, "PO-IT-001",
            [new CreatePurchaseLineRequest(product.Id, 10, 50m, 0.18m)], date.AddDays(30), warehouse.Id));
        Assert.AreEqual(590m, order.Total);
        Assert.AreEqual(0m, order.BalanceDue, "Una orden todavía no recibida no crea una cuenta por pagar.");

        var overdueOrder = await purchaseRepository.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(supplier.Id, "PO-IT-002",
            [new CreatePurchaseLineRequest(product.Id, 1, 40m, 0.18m)], date.AddDays(-35), warehouse.Id));
        var futureOrder = await purchaseRepository.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(supplier.Id, "PO-IT-003",
            [new CreatePurchaseLineRequest(product.Id, 1, 20m)], date.AddDays(30), warehouse.Id));
        Assert.AreEqual(0m, overdueOrder.BalanceDue);
        var searchedOrders = await purchaseRepository.GetPurchaseOrdersPageAsync("PO-IT-002", PurchaseStatus.Draft, page: 1, pageSize: 25);
        Assert.AreEqual(1, searchedOrders.TotalItems);
        Assert.AreEqual(overdueOrder.Id, searchedOrders.Items.Single().Id);
        Assert.AreEqual(1, searchedOrders.OpenOrders);
        var emptyPayables = await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 25);
        Assert.AreEqual(0, emptyPayables.Summary.OpenItems, "Las órdenes no recibidas no deben aparecer como pasivos.");
        Assert.AreEqual(0m, emptyPayables.Summary.GoodsReceivedNotInvoicedBalance);

        var firstReceipt = new ReceivePurchaseOrderRequest(Guid.NewGuid(), [new ReceivePurchaseLineRequest(order.Lines.Single().Id, 4)]);
        order = await purchaseRepository.ReceivePurchaseOrderAsync(order.Id, user.Id, firstReceipt);
        Assert.AreEqual(PurchaseStatus.PartiallyReceived, order.Status);
        Assert.AreEqual(4, order.Lines.Single().ReceivedQuantity);
        Assert.AreEqual(236m, order.BalanceDue, "El pasivo reconocido refleja las unidades recibidas, no todas las ordenadas.");
        order = await purchaseRepository.ReceivePurchaseOrderAsync(order.Id, user.Id, firstReceipt);
        Assert.AreEqual(4, order.Lines.Single().ReceivedQuantity, "El reintento de la misma recepción no repite el inventario.");
        var rejectedChangedReplay = false;
        try
        {
            await purchaseRepository.ReceivePurchaseOrderAsync(order.Id, user.Id,
                new ReceivePurchaseOrderRequest(firstReceipt.IdempotencyKey, [new ReceivePurchaseLineRequest(order.Lines.Single().Id, 5)]));
        }
        catch (DomainException) { rejectedChangedReplay = true; }
        Assert.IsTrue(rejectedChangedReplay, "La misma clave no puede representar cantidades diferentes.");
        order = await purchaseRepository.ReceivePurchaseOrderAsync(order.Id, user.Id,
            new ReceivePurchaseOrderRequest(Guid.NewGuid(), [new ReceivePurchaseLineRequest(order.Lines.Single().Id, 6)]));
        Assert.AreEqual(PurchaseStatus.Received, order.Status);
        Assert.AreEqual(590m, order.BalanceDue, "La recepción genera el pasivo por mercancía recibida.");
        overdueOrder = await purchaseRepository.ReceivePurchaseOrderAsync(overdueOrder.Id, user.Id,
            new ReceivePurchaseOrderRequest(Guid.NewGuid(), [new ReceivePurchaseLineRequest(overdueOrder.Lines.Single().Id, 1)]));
        futureOrder = await purchaseRepository.ReceivePurchaseOrderAsync(futureOrder.Id, user.Id,
            new ReceivePurchaseOrderRequest(Guid.NewGuid(), [new ReceivePurchaseLineRequest(futureOrder.Lines.Single().Id, 1)]));
        var firstPayablesPage = await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 1);
        var secondPayablesPage = await payablesRepository.GetOpenPayablesPageAsync(date, page: 2, pageSize: 1);
        Assert.AreEqual(0, firstPayablesPage.Summary.OpenItems, "Las recepciones sin factura no son cuentas por pagar.");
        Assert.AreEqual(0m, firstPayablesPage.Summary.TotalBalance);
        Assert.AreEqual(3, firstPayablesPage.Summary.GoodsReceivedNotInvoicedItems);
        Assert.AreEqual(657.2m, firstPayablesPage.Summary.GoodsReceivedNotInvoicedBalance);
        Assert.AreEqual(0, secondPayablesPage.Items.Count);

        var invoiceRepository = new EfSupplierInvoiceRepository(factory, context, new TenantAccessGuard(factory, clock));
        var invoiceable = await invoiceRepository.GetInvoiceableLinesAsync(order.Id);
        Assert.AreEqual(10, invoiceable.Single().AvailableToInvoice);
        var firstInvoiceRequest = new CreateSupplierInvoiceRequest(order.Id, "SUP-INV-001", date, date.AddDays(30), "Comprobante fiscal",
            [new SupplierInvoiceLineRequest(order.Lines.Single().Id, 4)]);
        var firstInvoice = await invoiceRepository.RegisterAsync(firstInvoiceRequest, user.Id, date);
        var invoiceReplay = await invoiceRepository.RegisterAsync(firstInvoiceRequest, user.Id, date);
        Assert.AreEqual(firstInvoice.Id, invoiceReplay.Id, "Repetir el mismo número y documento no duplica la factura.");
        Assert.AreEqual(236m, firstInvoice.Total);
        var beforePosting = await payablesRepository.GetOpenPayablesPageAsync(date.AddDays(-1), 1, 25);
        Assert.AreEqual(0m, beforePosting.Summary.TotalBalance, "C-02: una factura registrada después del corte no integra CxP histórica.");
        Assert.AreEqual(0m, beforePosting.Summary.GoodsReceivedNotInvoicedBalance, "C-02: las recepciones posteriores no integran GRNI histórico.");
        var duplicateInvoiceRejected = false;
        try
        {
            await invoiceRepository.RegisterAsync(
                firstInvoiceRequest with { Lines = [new SupplierInvoiceLineRequest(order.Lines.Single().Id, 5)] }, user.Id, date);
        }
        catch (DomainException) { duplicateInvoiceRejected = true; }
        Assert.IsTrue(duplicateInvoiceRejected, "Un número de factura existente no se puede reutilizar con otras cantidades.");
        var secondInvoice = await invoiceRepository.RegisterAsync(new CreateSupplierInvoiceRequest(order.Id, "SUP-INV-002", date,
            date.AddDays(30), null, [new SupplierInvoiceLineRequest(order.Lines.Single().Id, 6)]), user.Id, date);
        Assert.AreEqual(354m, secondInvoice.Total);
        Assert.AreEqual(0, (await invoiceRepository.GetInvoiceableLinesAsync(order.Id)).Single().AvailableToInvoice);
        var overdueInvoice = await invoiceRepository.RegisterAsync(new CreateSupplierInvoiceRequest(overdueOrder.Id, "SUP-INV-003",
            date.AddDays(-60), date.AddDays(-35), "Comprobante vencido", [new SupplierInvoiceLineRequest(overdueOrder.Lines.Single().Id, 1)]), user.Id, date);
        var futureInvoice = await invoiceRepository.RegisterAsync(new CreateSupplierInvoiceRequest(futureOrder.Id, "SUP-INV-004",
            date, date.AddDays(20), "Factura para aplicar saldo a favor", [new SupplierInvoiceLineRequest(futureOrder.Lines.Single().Id, 1)]), user.Id, date);
        var invoiceAging = await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 1);
        var invoiceAgingSecondPage = await payablesRepository.GetOpenPayablesPageAsync(date, page: 2, pageSize: 1);
        var allInvoiceAging = await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 25);
        Assert.AreEqual(657.2m, invoiceAging.Summary.TotalBalance);
        Assert.AreEqual(4, invoiceAging.Summary.OpenItems);
        Assert.AreEqual(0m, invoiceAging.Summary.GoodsReceivedNotInvoicedBalance);
        Assert.AreEqual(3, invoiceAging.Summary.Bands.Single(x => x.Bucket == PayableAgingBucket.Current).Count);
        Assert.AreEqual(1, invoiceAging.Summary.Bands.Single(x => x.Bucket == PayableAgingBucket.Days31To60).Count);
        Assert.AreEqual(overdueInvoice.Id, invoiceAging.Items.Single().SupplierInvoiceId, "La cartera ordena primero la factura con vencimiento más antiguo.");
        Assert.IsTrue(invoiceAgingSecondPage.Items.Single().SupplierInvoiceId is not null);
        Assert.AreEqual(date.AddDays(30), allInvoiceAging.Items.Single(x => x.SupplierInvoiceId == firstInvoice.Id).DueDate,
            "La factura aparece en cartera con su propio vencimiento.");
        await using (var invoiceCheck = new StoreDbContext(options))
        {
            invoiceCheck.CurrentTenantId = tenant.Id;
            Assert.AreEqual(2, await invoiceCheck.SupplierInvoices.CountAsync(x => x.PurchaseOrderId == order.Id));
            Assert.AreEqual(tenant.Id, (await invoiceCheck.PurchaseOrderLines.SingleAsync(x => x.Id == order.Lines.Single().Id)).TenantId,
                "La línea de compra conserva el tenant para proteger referencias compuestas.");
            var invoicedLineIds = await invoiceCheck.SupplierInvoiceLines.Where(x => x.TenantId == tenant.Id)
                .Select(x => x.PurchaseOrderLineId).ToListAsync();
            Assert.AreEqual(4, invoicedLineIds.Count);
            Assert.AreEqual(2, invoicedLineIds.Count(x => x == order.Lines.Single().Id));
            Assert.AreEqual(1, invoicedLineIds.Count(x => x == overdueOrder.Lines.Single().Id));
            Assert.AreEqual(4, await invoiceCheck.JournalEntries.CountAsync(x => x.SourceType == "PURCHASERECEIPT"),
                "Cada recepción reconoce inventario y GRNI.");
            var reclassifications = await invoiceCheck.JournalEntries.Include(x => x.Lines)
                .Where(x => x.SourceType == "SUPPLIERINVOICE").ToListAsync();
            Assert.AreEqual(4, reclassifications.Count, "Cada factura reclasifica GRNI a cuentas por pagar una sola vez.");
            Assert.AreEqual(657.2m, reclassifications.Sum(x => x.Lines.Where(line => line.AccountCode == "2200").Sum(line => line.Debit)));
            Assert.AreEqual(657.2m, reclassifications.Sum(x => x.Lines.Where(line => line.AccountCode == "2000").Sum(line => line.Credit)));
        }

        var paymentKey = Guid.NewGuid();
        var paymentRequest = new CreateSupplierPaymentRequest(paymentKey, 100m, SupplierPaymentMethod.BankTransfer, "TR-IT-001",
            SupplierInvoiceId: firstInvoice.Id);
        var unassignedPaymentRejected = false;
        try
        {
            await purchaseRepository.RecordSupplierPaymentAsync(order.Id, user.Id,
                new CreateSupplierPaymentRequest(Guid.NewGuid(), .01m, SupplierPaymentMethod.BankTransfer, "TR-IT-UNASSIGNED"));
        }
        catch (DomainException) { unassignedPaymentRejected = true; }
        Assert.IsTrue(unassignedPaymentRejected, "Un pago no puede quedar sin aplicar cuando el saldo ya está cubierto por facturas.");
        var invoiceOverpaymentRejected = false;
        try
        {
            await purchaseRepository.RecordSupplierPaymentAsync(order.Id, user.Id,
                paymentRequest with { Amount = 237m, IdempotencyKey = Guid.NewGuid() });
        }
        catch (DomainException) { invoiceOverpaymentRejected = true; }
        Assert.IsTrue(invoiceOverpaymentRejected, "No se permite pagar por encima del saldo individual de la factura.");
        order = await purchaseRepository.RecordSupplierPaymentAsync(order.Id, user.Id, paymentRequest);
        Assert.AreEqual(490m, order.BalanceDue);
        var agingSummary = (await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 25)).Summary;
        Assert.AreEqual(557.2m, agingSummary.TotalBalance, "El resumen descuenta pagos confirmados y conserva las otras facturas pendientes.");
        var replay = await purchaseRepository.RecordSupplierPaymentAsync(order.Id, user.Id, paymentRequest);
        Assert.AreEqual(490m, replay.BalanceDue);
        var changedAllocationRejected = false;
        try
        {
            await purchaseRepository.RecordSupplierPaymentAsync(order.Id, user.Id,
                paymentRequest with { SupplierInvoiceId = secondInvoice.Id });
        }
        catch (DomainException) { changedAllocationRejected = true; }
        Assert.IsTrue(changedAllocationRejected, "Una clave de idempotencia no puede trasladarse a otra factura.");
        order = await purchaseRepository.RecordSupplierPaymentAsync(order.Id, user.Id,
            new CreateSupplierPaymentRequest(Guid.NewGuid(), 136m, SupplierPaymentMethod.BankTransfer, "TR-IT-002",
                SupplierInvoiceId: firstInvoice.Id));
        Assert.AreEqual(354m, order.BalanceDue);
        order = await purchaseRepository.RecordSupplierPaymentAsync(order.Id, user.Id,
            new CreateSupplierPaymentRequest(Guid.NewGuid(), 354m, SupplierPaymentMethod.BankTransfer, "TR-IT-003",
                SupplierInvoiceId: secondInvoice.Id));
        Assert.AreEqual(0m, order.BalanceDue);
        overdueOrder = await purchaseRepository.RecordSupplierPaymentAsync(overdueOrder.Id, user.Id,
            new CreateSupplierPaymentRequest(Guid.NewGuid(), 20m, SupplierPaymentMethod.BankTransfer, "TR-IT-004",
                SupplierInvoiceId: overdueInvoice.Id));
        agingSummary = (await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 25)).Summary;
        Assert.AreEqual(2, agingSummary.OpenItems);
        Assert.AreEqual(47.2m, agingSummary.TotalBalance);
        Assert.AreEqual(0m, agingSummary.GoodsReceivedNotInvoicedBalance);

        var creditNoteRepository = new EfSupplierCreditNoteRepository(factory, context,
            new TenantAccessGuard(factory, clock), NullLogger<EfSupplierCreditNoteRepository>.Instance);
        var returnable = await creditNoteRepository.GetReturnableLinesAsync(overdueInvoice.Id);
        Assert.AreEqual(1, returnable.Count);
        Assert.AreEqual(1, returnable.Single().AvailableToReturn);
        var creditNoteRequest = new CreateSupplierCreditNoteRequest(Guid.NewGuid(), overdueInvoice.Id, "SUP-CN-001", "Devolución de prueba",
            [new CreateSupplierCreditNoteLineRequest(returnable.Single().SupplierInvoiceLineId, 1)]);
        var creditNote = await creditNoteRepository.RegisterAsync(creditNoteRequest, user.Id, date);
        Assert.AreEqual(47.2m, creditNote.Total);
        Assert.AreEqual(7.2m, creditNote.TaxAmount, "La devolución revierte el impuesto calculado en la línea original.");
        var creditNoteReplay = await creditNoteRepository.RegisterAsync(creditNoteRequest, user.Id, date);
        Assert.AreEqual(creditNote.Id, creditNoteReplay.Id, "El reintento idempotente no duplica la devolución.");
        var changedCreditNoteRejected = false;
        try
        {
            await creditNoteRepository.RegisterAsync(creditNoteRequest with { Reference = "Referencia diferente" }, user.Id, date);
        }
        catch (DomainException) { changedCreditNoteRejected = true; }
        Assert.IsTrue(changedCreditNoteRejected, "La misma clave no puede representar una nota distinta.");
        var payablesAfterCredit = await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 25);
        Assert.AreEqual(27.2m, creditNote.AppliedToInvoiceAmount);
        Assert.AreEqual(20m, creditNote.UnappliedAmount);
        Assert.AreEqual(1, payablesAfterCredit.Summary.OpenItems, "La nota reduce la factura original y conserva el excedente como crédito a favor.");
        Assert.AreEqual(20m, payablesAfterCredit.Summary.TotalBalance);
        Assert.AreEqual(0, (await creditNoteRepository.GetReturnableLinesAsync(overdueInvoice.Id)).Single().AvailableToReturn);
        var availableCredits = await creditNoteRepository.GetAvailableCreditsAsync(null);
        Assert.AreEqual(20m, availableCredits.Single().RemainingAmount);
        var openTargetInvoices = await creditNoteRepository.GetOpenInvoicesForSupplierAsync(supplier.Id);
        Assert.AreEqual(futureInvoice.Id, openTargetInvoices.Single().SupplierInvoiceId);
        var advanceRepository = new EfSupplierAdvanceRepository(factory, context, new TenantAccessGuard(factory, clock),
            NullLogger<EfSupplierAdvanceRepository>.Instance);
        var advanceRequest = new CreateSupplierAdvanceRequest(Guid.NewGuid(), supplier.Id, 10m,
            SupplierPaymentMethod.BankTransfer, "TR-ADV-IT-001");
        var advance = await advanceRepository.RegisterAsync(advanceRequest, user.Id, date);
        var advanceReplay = await advanceRepository.RegisterAsync(advanceRequest, user.Id, date);
        Assert.AreEqual(advance.Id, advanceReplay.Id, "Reintentar el anticipo no duplica la salida bancaria.");
        Assert.AreEqual(10m, (await advanceRepository.GetAvailableAsync(null)).Single().RemainingAmount);
        var advanceApplicationRequest = new CreateSupplierAdvanceApplicationRequest(Guid.NewGuid(), advance.Id, futureInvoice.Id, 10m);
        var advanceApplication = await advanceRepository.ApplyAsync(advanceApplicationRequest, user.Id, date);
        var advanceApplicationReplay = await advanceRepository.ApplyAsync(advanceApplicationRequest, user.Id, date);
        Assert.AreEqual(advanceApplication.Id, advanceApplicationReplay.Id, "Reintentar la aplicación no consume el saldo dos veces.");
        Assert.AreEqual(0, (await advanceRepository.GetAvailableAsync(null)).Count);
        Assert.AreEqual(10m, (await advanceRepository.GetOpenInvoicesForSupplierAsync(supplier.Id)).Single().BalanceDue);
        Assert.AreEqual(1, (await advanceRepository.GetRecentApplicationsAsync(10)).Count);
        var applicationRequest = new CreateSupplierCreditApplicationRequest(Guid.NewGuid(), creditNote.Id, futureInvoice.Id, 10m);
        var application = await creditNoteRepository.ApplyCreditAsync(applicationRequest, user.Id, date);
        Assert.AreEqual(10m, application.Amount);
        var applicationReplay = await creditNoteRepository.ApplyCreditAsync(applicationRequest, user.Id, date);
        Assert.AreEqual(application.Id, applicationReplay.Id, "El reintento no vuelve a consumir el crédito.");
        var applicationHistory = await creditNoteRepository.GetRecentApplicationsAsync(10);
        Assert.AreEqual(1, applicationHistory.Count);
        Assert.AreEqual("SUP-CN-001", applicationHistory.Single().CreditNoteNumber);
        Assert.AreEqual("SUP-INV-004", applicationHistory.Single().InvoiceNumber);
        var remainingCreditBalance = await creditNoteRepository.GetAvailableCreditsAsync(null);
        Assert.AreEqual(1, remainingCreditBalance.Count, "El saldo sobrante de la nota permanece disponible después de aplicar solo una parte.");
        Assert.AreEqual(10m, remainingCreditBalance.Single().RemainingAmount);
        payablesAfterCredit = await payablesRepository.GetOpenPayablesPageAsync(date, page: 1, pageSize: 25);
        Assert.AreEqual(0, payablesAfterCredit.Summary.OpenItems);
        Assert.AreEqual(0m, payablesAfterCredit.Summary.TotalBalance);

        await using var verify = new StoreDbContext(options);
        verify.CurrentTenantId = tenant.Id;
        var persistedProduct = await verify.Products.SingleAsync(x => x.Id == product.Id);
        Assert.AreEqual(11, persistedProduct.StockOnHand);
        Assert.AreEqual(46.6667m, persistedProduct.UnitCost, "El costo promedio incluye las recepciones de RD$50, RD$40 y RD$20.");
        Assert.AreEqual(11, (await verify.WarehouseStocks.SingleAsync(x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id)).Quantity);
        var receipts = await verify.JournalEntries.Include(x => x.Lines).Where(x => x.SourceType == "PURCHASERECEIPT").ToListAsync();
        Assert.AreEqual(4, receipts.Count, "Cada recepción parcial tiene su asiento.");
        Assert.IsTrue(receipts.All(x => x.EntryDate == date), "Las recepciones usan la fecha del negocio, no el día UTC del servidor.");
        Assert.AreEqual(2, await verify.PurchaseReceiptBatches.CountAsync(x => x.PurchaseOrderId == order.Id));
        Assert.AreEqual(2, await verify.InventoryMovements.CountAsync(x => x.Reference == order.Number));
        var persistedCreditNote = await verify.SupplierCreditNotes.Include(x => x.Lines).SingleAsync(x => x.Id == creditNote.Id);
        Assert.AreEqual(1, persistedCreditNote.Lines.Single().Quantity);
        var supplierReturn = await verify.InventoryMovements.SingleAsync(x => x.Type == InventoryMovementType.SupplierReturn);
        Assert.AreEqual(-1, supplierReturn.QuantityDelta);
        Assert.AreEqual(creditNote.Id, supplierReturn.SourceDocumentId);
        Assert.IsNotNull(supplierReturn.ValuationAmountSnapshot);
        var receiptMovements = await verify.InventoryMovements.Where(x => x.Reference == order.Number).ToListAsync();
        var receiptBatchIds = await verify.PurchaseReceiptBatches.Where(x => x.PurchaseOrderId == order.Id).Select(x => x.Id).ToListAsync();
        Assert.IsTrue(receiptMovements.All(x => x.SourceDocumentId.HasValue && receiptBatchIds.Contains(x.SourceDocumentId.Value) && x.CostedQuantitySnapshot == x.QuantityDelta));
        var creditNoteJournal = await verify.JournalEntries.Include(x => x.Lines)
            .SingleAsync(x => x.SourceType == "SUPPLIERCREDITNOTE" && x.SourceId == creditNote.Id);
        Assert.AreEqual(creditNoteJournal.Lines.Sum(x => x.Debit), creditNoteJournal.Lines.Sum(x => x.Credit),
            "El asiento de devolución queda cuadrado.");
        Assert.AreEqual(27.2m, creditNoteJournal.Lines.Single(x => x.AccountCode == "2000").Debit);
        Assert.AreEqual(7.2m, creditNoteJournal.Lines.Single(x => x.AccountCode == "1300").Credit);
        Assert.AreEqual(20m, creditNoteJournal.Lines.Single(x => x.AccountCode == "1210").Debit);
        var applicationJournal = await verify.JournalEntries.Include(x => x.Lines)
            .SingleAsync(x => x.SourceType == "SUPPLIERCREDITAPPLICATION" && x.SourceId == application.Id);
        Assert.AreEqual(10m, applicationJournal.Lines.Single(x => x.AccountCode == "2000").Debit);
        Assert.AreEqual(10m, applicationJournal.Lines.Single(x => x.AccountCode == "1210").Credit);
        Assert.AreEqual(applicationJournal.Lines.Sum(x => x.Debit), applicationJournal.Lines.Sum(x => x.Credit));
        var advanceJournal = await verify.JournalEntries.Include(x => x.Lines)
            .SingleAsync(x => x.SourceType == "SUPPLIERADVANCE" && x.SourceId == advance.Id);
        Assert.AreEqual(10m, advanceJournal.Lines.Single(x => x.AccountCode == "1210").Debit);
        Assert.AreEqual(10m, advanceJournal.Lines.Single(x => x.AccountCode == "1010").Credit);
        var advanceApplicationJournal = await verify.JournalEntries.Include(x => x.Lines)
            .SingleAsync(x => x.SourceType == "SUPPLIERADVANCEAPPLICATION" && x.SourceId == advanceApplication.Id);
        Assert.AreEqual(10m, advanceApplicationJournal.Lines.Single(x => x.AccountCode == "2000").Debit);
        Assert.AreEqual(10m, advanceApplicationJournal.Lines.Single(x => x.AccountCode == "1210").Credit);
        Assert.AreEqual(advanceApplicationJournal.Lines.Sum(x => x.Debit), advanceApplicationJournal.Lines.Sum(x => x.Credit));
        Assert.AreEqual(657.2m, receipts.Sum(x => x.Lines.Sum(line => line.Debit)));
        Assert.AreEqual(657.2m, receipts.Sum(x => x.Lines.Sum(line => line.Credit)));
        Assert.IsTrue(receipts.All(x => x.Lines.Sum(line => line.Debit) == x.Lines.Sum(line => line.Credit)));
        Assert.AreEqual(657.2m, receipts.Sum(x => x.Lines.Where(line => line.AccountCode == "2200").Sum(line => line.Credit)));
        var payments = await verify.SupplierPayments.CountAsync(x => x.PurchaseOrderId == order.Id);
        Assert.AreEqual(3, payments, "El reintento no duplica el abono al proveedor y cada pago queda asignado a su factura.");
        var paymentEntries = await verify.JournalEntries.Include(x => x.Lines).Where(x => x.SourceType == "SUPPLIERPAYMENT").ToListAsync();
        Assert.AreEqual(4, paymentEntries.Count);
        Assert.IsTrue(paymentEntries.All(x => x.EntryDate == date), "Los pagos a proveedores usan la fecha contable del negocio.");
        Assert.AreEqual(610m, paymentEntries.Sum(x => x.Lines.Sum(line => line.Debit)));
        Assert.AreEqual(610m, paymentEntries.Sum(x => x.Lines.Sum(line => line.Credit)));
        var advanceAudit = await verify.TenantAuditEvents.AsNoTracking().SingleAsync(x => x.EntityType == nameof(SupplierAdvance)
            && x.EntityId == advance.Id && x.Action == AuditAction.Created);
        Assert.AreEqual(user.Id, advanceAudit.ActorUserId, "El registro de auditoría identifica al usuario autenticado.");
        var changedFields = JsonSerializer.Deserialize<string[]>(advanceAudit.ChangedFieldsJson!);
        CollectionAssert.Contains(changedFields!, nameof(SupplierAdvance.Amount));
        Assert.IsNotNull(advanceAudit.ChangedValuesJson, "El historial aporta diferencias estructuradas para importes numéricos no sensibles.");
        using (var auditValues = JsonDocument.Parse(advanceAudit.ChangedValuesJson!))
        {
            var amountChange = auditValues.RootElement.EnumerateArray().Single(x => x.GetProperty("Field").GetString() == nameof(SupplierAdvance.Amount));
            Assert.AreEqual("10", amountChange.GetProperty("After").GetString());
            Assert.IsFalse(amountChange.GetProperty("Redacted").GetBoolean());
        }
        Assert.AreEqual(1, await verify.TenantAuditEvents.CountAsync(x => x.EntityType == nameof(SupplierAdvanceApplication)
            && x.EntityId == advanceApplication.Id && x.Action == AuditAction.Created));
        await using var otherTenantAuditContext = new StoreDbContext(options) { CurrentTenantId = Guid.NewGuid() };
        Assert.AreEqual(0, await otherTenantAuditContext.TenantAuditEvents.AsNoTracking().CountAsync(),
            "El historial no expone eventos de otra empresa aunque se consulte la tabla directamente.");

        var historicalOrder = await purchaseRepository.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(supplier.Id, "C02-CUTOFF",
            [new CreatePurchaseLineRequest(product.Id, 1, 100m, 0m)], date.AddDays(30), warehouse.Id));
        historicalOrder = await purchaseRepository.ReceivePurchaseOrderAsync(historicalOrder.Id, user.Id,
            new ReceivePurchaseOrderRequest(Guid.NewGuid(), [new ReceivePurchaseLineRequest(historicalOrder.Lines.Single().Id, 1)]));
        var historicalInvoice = await invoiceRepository.RegisterAsync(new CreateSupplierInvoiceRequest(historicalOrder.Id, "C02-OLD-ISSUE",
            date.AddDays(-30), date.AddDays(30), null, [new SupplierInvoiceLineRequest(historicalOrder.Lines.Single().Id, 1)]), user.Id, date);
        Assert.AreEqual(0m, (await payablesRepository.GetOpenPayablesPageAsync(date.AddDays(-1), 1, 25)).Summary.TotalBalance,
            "La emisión antigua no adelanta el reconocimiento de una factura registrada hoy.");
        var tomorrowClock = new FixedClock(date.AddDays(1));
        var tomorrowRepository = new EfPurchaseOrderRepository(factory, context, new TenantAccessGuard(factory, tomorrowClock), tomorrowClock,
            NullLogger<EfPurchaseOrderRepository>.Instance);
        await tomorrowRepository.RecordSupplierPaymentAsync(historicalOrder.Id, user.Id,
            new CreateSupplierPaymentRequest(Guid.NewGuid(), 60m, SupplierPaymentMethod.BankTransfer, "C02-TOMORROW", SupplierInvoiceId: historicalInvoice.Id));
        Assert.AreEqual(100m, (await payablesRepository.GetOpenPayablesPageAsync(date, 1, 25)).Summary.TotalBalance,
            "El pago contabilizado mañana no reduce el saldo de hoy.");
        Assert.AreEqual(40m, (await payablesRepository.GetOpenPayablesPageAsync(date.AddDays(1), 1, 25)).Summary.TotalBalance);
        await using (var legacyDb = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            var legacyLine = new PurchaseOrderLine(product.Id, product.Sku, product.Name, 1, 100m, 0m);
            var legacyOrder = new PurchaseOrder(tenant.Id, "C02-LEGACY", supplier, [legacyLine], warehouseId: warehouse.Id);
            legacyOrder.Receive(legacyLine.Id, 1);
            legacyDb.PurchaseOrders.Add(legacyOrder);
            await legacyDb.SaveChangesAsync();
        }
        Assert.AreEqual(100m, (await payablesRepository.GetOpenPayablesPageAsync(date, 1, 25)).Summary.GoodsReceivedNotInvoicedBalance,
            "El saldo actual de una recepción anterior sin asiento no desaparece del informe.");
        await Assert.ThrowsAsync<DomainException>(() => payablesRepository.GetOpenPayablesPageAsync(date.AddDays(-1), 1, 25));
    }

    [TestMethod]
    public async Task InventoryTransfers_ReplayOriginalBalancesAndRejectChangedPayloadAcrossActors()
    {
        var connection = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).Options;
        var tenant = new Tenant("Traslados C03", "c03-transfer", "c03@example.test", "America/Santo_Domingo");
        var source = new Warehouse(tenant.Id, "SOURCE", "Origen");
        var target = new Warehouse(tenant.Id, "TARGET", "Destino");
        var product = new Product(tenant.Id, "C03", "Producto traslado", "Prueba", 100m, 20, initialUnitCost: 25m);
        ApplicationUser Actor(string name) => new() { Id = Guid.NewGuid(), TenantId = tenant.Id,
            DisplayName = name, UserName = name + "@example.test", SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var actor = Actor("c03-first"); var second = Actor("c03-second");
        await using (var db = new StoreDbContext(options) { CurrentTenantId = tenant.Id })
        {
            await db.Database.MigrateAsync();
            db.Tenants.Add(tenant); db.Users.AddRange(actor, second); db.Warehouses.AddRange(source, target); db.Products.Add(product);
            db.WarehouseStocks.AddRange(new WarehouseStock(tenant.Id, source.Id, product.Id, 20), new WarehouseStock(tenant.Id, target.Id, product.Id, 0));
            await db.SaveChangesAsync();
        }
        var factory = new PurchaseTestContextFactory(options); var clock = new FixedClock(new DateOnly(2026, 12, 14));
        EfInventoryOperationsRepository Repository(Guid user) => new(factory, new PurchaseTestTenantContext(tenant.Id, user), new TenantAccessGuard(factory, clock), clock);
        var firstRepository = Repository(actor.Id); var secondRepository = Repository(second.Id);
        var request = new InventoryTransferRequest(product.Id, source.Id, target.Id, 3, "C03 mismo documento", Guid.NewGuid());
        var results = await Task.WhenAll(firstRepository.TransferInventoryAsync(request), secondRepository.TransferInventoryAsync(request));
        Assert.AreEqual(results[0], results[1], "Dos actores concurrentes recuperan una única operación.");
        Assert.AreEqual(17, results[0].SourceBalance); Assert.AreEqual(3, results[0].DestinationBalance);
        await firstRepository.TransferInventoryAsync(request with { IdempotencyKey = Guid.NewGuid(), Quantity = 2 });
        Assert.AreEqual(results[0], await secondRepository.TransferInventoryAsync(request), "Reintentar después devuelve los saldos originales, no los actuales.");
        await Assert.ThrowsAsync<DomainException>(() => firstRepository.TransferInventoryAsync(request with { Quantity = 4 }));
        await Assert.ThrowsAsync<DomainException>(() => firstRepository.TransferInventoryAsync(request with { Reference = "Otra referencia" }));
        await Assert.ThrowsAsync<DomainException>(() => firstRepository.TransferInventoryAsync(request with { IdempotencyKey = Guid.Empty }));
        await Assert.ThrowsAsync<DomainException>(() => firstRepository.TransferInventoryAsync(request with { IdempotencyKey = Guid.NewGuid(), Quantity = 99 }));
        await using var verify = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(2, await verify.InventoryTransfers.CountAsync());
        Assert.AreEqual(4, await verify.InventoryMovements.CountAsync(x => x.ProductId == product.Id));
        Assert.AreEqual(15, (await verify.WarehouseStocks.SingleAsync(x => x.WarehouseId == source.Id)).Quantity);
        Assert.AreEqual(5, (await verify.WarehouseStocks.SingleAsync(x => x.WarehouseId == target.Id)).Quantity);
        Assert.AreEqual(20, (await verify.Products.SingleAsync(x => x.Id == product.Id)).StockOnHand);
        Assert.AreEqual(25m, (await verify.Products.SingleAsync(x => x.Id == product.Id)).UnitCost);
        var operation = await verify.InventoryTransfers.SingleAsync(x => x.IdempotencyKey == request.IdempotencyKey);
        Assert.IsTrue(operation.ActorUserId == actor.Id || operation.ActorUserId == second.Id);
        Assert.AreEqual(tenant.Id, operation.TenantId);
        await using var foreign = new StoreDbContext(options) { CurrentTenantId = Guid.NewGuid() };
        Assert.AreEqual(0, await foreign.InventoryTransfers.CountAsync());
        Assert.AreEqual(2, await verify.TenantAuditEvents.CountAsync(x => x.EntityType == nameof(InventoryTransfer)), "Cada traslado genera una sola evidencia de auditoría.");
        var otherTenant = new Tenant("Otra empresa C03", "c03-private", "c03-private@example.test", "America/Santo_Domingo");
        var otherActor = new ApplicationUser { Id = Guid.NewGuid(), TenantId = otherTenant.Id, DisplayName = "Privado", UserName = "c03-private@example.test", SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
        var otherSource = new Warehouse(otherTenant.Id, "SOURCE", "Origen privado");
        var otherTarget = new Warehouse(otherTenant.Id, "TARGET", "Destino privado");
        var otherProduct = new Product(otherTenant.Id, "C03", "Producto privado", "Prueba", 100m, 10);
        await using (var otherDb = new StoreDbContext(options) { CurrentTenantId = otherTenant.Id })
        {
            otherDb.Tenants.Add(otherTenant); otherDb.Users.Add(otherActor); otherDb.Warehouses.AddRange(otherSource, otherTarget); otherDb.Products.Add(otherProduct);
            otherDb.WarehouseStocks.AddRange(new WarehouseStock(otherTenant.Id, otherSource.Id, otherProduct.Id, 10), new WarehouseStock(otherTenant.Id, otherTarget.Id, otherProduct.Id, 0));
            await otherDb.SaveChangesAsync();
        }
        var otherRepository = new EfInventoryOperationsRepository(factory, new PurchaseTestTenantContext(otherTenant.Id, otherActor.Id), new TenantAccessGuard(factory, clock), clock);
        await Assert.ThrowsAsync<DomainException>(() => otherRepository.TransferInventoryAsync(request));
        var otherResult = await otherRepository.TransferInventoryAsync(request with { ProductId = otherProduct.Id, SourceWarehouseId = otherSource.Id, DestinationWarehouseId = otherTarget.Id });
        Assert.AreEqual(7, otherResult.SourceBalance, "La misma clave en otra empresa pertenece a otra operación aislada.");
        Assert.AreEqual(results[0], await firstRepository.TransferInventoryAsync(request));
        var uncertainOptions = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connection!).AddInterceptors(new ThrowOnceAfterCommit()).Options;
        var uncertainFactory = new PurchaseTestContextFactory(uncertainOptions);
        var uncertainRepository = new EfInventoryOperationsRepository(uncertainFactory, new PurchaseTestTenantContext(tenant.Id, actor.Id), new TenantAccessGuard(uncertainFactory, clock), clock);
        var uncertainRequest = request with { IdempotencyKey = Guid.NewGuid(), Quantity = 1 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => uncertainRepository.TransferInventoryAsync(uncertainRequest));
        var recovered = await firstRepository.TransferInventoryAsync(uncertainRequest);
        Assert.AreEqual(14, recovered.SourceBalance); Assert.AreEqual(6, recovered.DestinationBalance);
        await using var recoveredDb = new StoreDbContext(options) { CurrentTenantId = tenant.Id };
        Assert.AreEqual(3, await recoveredDb.InventoryTransfers.CountAsync());
        Assert.AreEqual(6, await recoveredDb.InventoryMovements.CountAsync(x => x.ProductId == product.Id), "La respuesta perdida después del commit no duplica movimientos al reintentar.");
    }
    private sealed class ThrowOnceAfterCommit : Microsoft.EntityFrameworkCore.Diagnostics.DbTransactionInterceptor
    {
        private int _pending = 1;
        public override Task TransactionCommittedAsync(System.Data.Common.DbTransaction transaction,
            Microsoft.EntityFrameworkCore.Diagnostics.TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _pending, 0) == 1) throw new InvalidOperationException("Simulación de respuesta perdida después del commit.");
            return Task.CompletedTask;
        }
    }
    private sealed class PurchaseTestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class PurchaseTestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId { get; private set; } = userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Test tenant missing.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
        public void SetUser(Guid? value) => CurrentUserId = value;
    }

    private sealed class FixedClock(DateOnly date, bool freezeBusinessDate = false) : IBusinessClock
    {
        public DateTimeOffset UtcNow => new(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        public DateTimeOffset ToBusinessTime(DateTimeOffset instantUtc) =>
            freezeBusinessDate ? new DateTimeOffset(date.ToDateTime(TimeOnly.FromDateTime(instantUtc.UtcDateTime)), TimeSpan.Zero) : instantUtc;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(date, date);
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly startInclusive, DateOnly endInclusive) =>
            (new DateTimeOffset(startInclusive.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                new DateTimeOffset(endInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    }
}
