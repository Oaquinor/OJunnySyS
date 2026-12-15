using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class CustomerCatalogIntegrationTests
{
    [TestMethod]
    public async Task CustomerRepository_PaginatesSearchesMaintainsRecordsAndEnforcesTenantIsolation()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa clientes " + suffix, "customer-catalog-" + suffix, "catalog-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa " + suffix, "customer-catalog-other-" + suffix, "other-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador de catálogo",
            UserName = "catalog-user-" + suffix + "@example.test", NormalizedUserName = ("catalog-user-" + suffix + "@example.test").ToUpperInvariant(),
            Email = "catalog-user-" + suffix + "@example.test", NormalizedEmail = ("catalog-user-" + suffix + "@example.test").ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, otherTenant);
            db.Users.Add(user);
            db.CurrentTenantId = tenant.Id;
            db.Customers.AddRange(Enumerable.Range(1, 31).Select(number => new Customer(tenant.Id, $"Cliente {number:00}", "Prueba",
                $"customer-{number:00}-{suffix}@example.test", $"809555{number:04}")));
            await db.SaveChangesAsync();
        }
        var otherUserId = Guid.NewGuid();
        await using (var otherDb = new StoreDbContext(options))
        {
            otherDb.CurrentTenantId = otherTenant.Id;
            otherDb.Users.Add(new ApplicationUser { Id = otherUserId, TenantId = otherTenant.Id,
                UserName = "other-crm-" + suffix + "@example.test", SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() });
            otherDb.Customers.Add(new Customer(otherTenant.Id, "Cliente privado", "Ajeno", "private-" + suffix + "@example.test", "8095559999"));
            await otherDb.SaveChangesAsync();
        }

        var clock = new CustomerCatalogTestClock();
        var tenantContext = new CustomerCatalogTestTenantContext(tenant.Id, user.Id);
        var factory = new CustomerCatalogTestContextFactory(options);
        var repository = new EfCustomerRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));

        var firstPage = await repository.GetCustomersPageAsync(null, page: 1, pageSize: 25);
        var secondPage = await repository.GetCustomersPageAsync(null, page: 2, pageSize: 25);
        Assert.AreEqual(31, await repository.CountCustomersAsync(null));
        Assert.AreEqual(25, firstPage.Count);
        Assert.AreEqual(6, secondPage.Count);
        Assert.AreEqual(31, firstPage.Concat(secondPage).Select(x => x.Id).Distinct().Count());
        await using (var activityDb = new StoreDbContext(options))
        {
            activityDb.CurrentTenantId = tenant.Id;
            var opportunities = Enumerable.Range(1, 305).Select(number =>
                new OJunnySyS.Domain.Crm.Opportunity(tenant.Id, firstPage[0].Id, $"Oportunidad {number}", 10m, null, null)).ToArray();
            opportunities[0].MoveTo(OJunnySyS.Domain.Crm.OpportunityStage.Won, clock.UtcNow);
            activityDb.Opportunities.AddRange(opportunities);
            activityDb.CrmActivities.AddRange(Enumerable.Range(1, 305).Select(number =>
                new OJunnySyS.Domain.Crm.CrmActivity(tenant.Id, firstPage[0].Id, null, user.Id,
                    OJunnySyS.Domain.Crm.CrmActivityKind.Task, $"Seguimiento {number}", null, clock.UtcNow, null, null)));
            await activityDb.SaveChangesAsync();
        }
        var crm = new EfCrmRepository(factory, tenantContext, new TenantAccessGuard(factory, clock), clock);
        var opportunityFirst = await crm.GetOpportunitiesPageAsync(null, 1, 25);
        var opportunityLast = await crm.GetOpportunitiesPageAsync(null, 13, 25);
        Assert.AreEqual(305, opportunityFirst.TotalCount);
        Assert.AreEqual(304, opportunityFirst.OpenCount);
        Assert.AreEqual(3040m, opportunityFirst.OpenValue);
        Assert.AreEqual(25, opportunityFirst.Items.Count);
        Assert.AreEqual(5, opportunityLast.Items.Count);
        Assert.IsFalse(opportunityFirst.Items.Select(x => x.Id).Intersect(opportunityLast.Items.Select(x => x.Id)).Any());
        var activitiesFirst = await crm.GetActivitiesPageAsync(null, false, 1, 25);
        var activitiesLast = await crm.GetActivitiesPageAsync(null, false, 13, 25);
        Assert.AreEqual(305, activitiesFirst.TotalCount);
        Assert.AreEqual(305, activitiesFirst.OpenTasksCount);
        Assert.AreEqual(25, activitiesFirst.Items.Count);
        Assert.AreEqual(5, activitiesLast.Items.Count);
        Assert.IsFalse(activitiesFirst.Items.Select(x => x.Id).Intersect(activitiesLast.Items.Select(x => x.Id)).Any());
        Assert.AreEqual(0, (await crm.GetActivitiesPageAsync(firstPage[1].Id, false, 1, 25)).TotalCount);
        var otherCrm = new EfCrmRepository(factory, new CustomerCatalogTestTenantContext(otherTenant.Id, otherUserId), new TenantAccessGuard(factory, clock), clock);
        Assert.AreEqual(0, (await otherCrm.GetActivitiesPageAsync(null, false, 1, 25)).TotalCount);
        var customRoleId = Guid.NewGuid();
        await using (var roleDb = new StoreDbContext(options))
        {
            var member = await roleDb.Users.SingleAsync(x => x.Id == user.Id);
            member.EmailConfirmed = true;
            roleDb.Roles.Add(new IdentityRole<Guid> { Id = customRoleId,
                Name = TenantRoleIdentity.CustomRoleName(tenant.Id, customRoleId) });
            roleDb.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = customRoleId });
            roleDb.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = customRoleId,
                ClaimType = TenantPermissions.ClaimType, ClaimValue = TenantPermissions.CrmManage });
            await roleDb.SaveChangesAsync();
        }
        var assignedTask = await crm.CreateActivityAsync(new(firstPage[0].Id, null,
            OJunnySyS.Domain.Crm.CrmActivityKind.Task, "Responsable con rol personalizado", null, null, user.Id), user.Id);
        Assert.AreEqual(user.Id, assignedTask.AssignedToUserId);
        var reprogrammed = await crm.UpdateTaskAsync(assignedTask.Id,
            new("Visita reprogramada", "Confirmar disponibilidad", clock.UtcNow.AddDays(3), null, assignedTask.EditVersion));
        Assert.AreEqual("Visita reprogramada", reprogrammed.Subject);
        Assert.AreEqual(assignedTask.CustomerId, reprogrammed.CustomerId);
        Assert.AreEqual(assignedTask.OccurredAtUtc, reprogrammed.OccurredAtUtc);
        Assert.IsNull(reprogrammed.AssignedToUserId);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => crm.UpdateTaskAsync(assignedTask.Id,
            new("Cambios obsoletos", null, null, null, assignedTask.EditVersion)));
        await Assert.ThrowsAsync<DomainException>(() => otherCrm.UpdateTaskAsync(assignedTask.Id,
            new("Otra empresa", null, null, null, reprogrammed.EditVersion)));
        await Assert.ThrowsAsync<DomainException>(() => crm.UpdateTaskAsync(assignedTask.Id,
            new("Usuario ajeno", null, null, otherUserId, reprogrammed.EditVersion)));
        await crm.CompleteTaskAsync(assignedTask.Id);
        var completed = (await crm.GetActivitiesAsync()).Single(x => x.Id == assignedTask.Id);
        await Assert.ThrowsAsync<DomainException>(() => crm.UpdateTaskAsync(completed.Id,
            new("Modificar cerrada", null, null, null, completed.EditVersion)));

        await using (var roleDb = new StoreDbContext(options))
        {
            roleDb.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = customRoleId,
                ClaimType = TenantRoleIdentity.ActiveClaimType, ClaimValue = "false" });
            await roleDb.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<DomainException>(() => crm.CreateActivityAsync(new(firstPage[0].Id, null,
            OJunnySyS.Domain.Crm.CrmActivityKind.Task, "Rol desactivado", null, null, user.Id), user.Id));
        Assert.AreEqual(1, await repository.CountCustomersAsync("Cliente 30 Prueba"));
        Assert.AreEqual(0, await repository.CountCustomersAsync("Cliente privado"), "El catálogo no debe revelar datos de otra empresa.");
        Assert.AreEqual(1, (await repository.SearchCustomersAsync("Cliente 30 Prueba")).Count);

        var created = await repository.CreateCustomerAsync("Nuevo", "Cliente", $"new-{suffix}@example.test", "8095551212", null);
        var updated = await repository.UpdateCustomerAsync(created.Id,
            new UpdateCustomerRequest("Nuevo", "Actualizado", created.Email, created.Phone, null, created.Revision));
        Assert.AreEqual("Nuevo Actualizado", updated.FullName);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => repository.UpdateCustomerAsync(created.Id,
            new UpdateCustomerRequest("Nuevo", "Obsoleto", created.Email, created.Phone, null, created.Revision)));
        var deactivated = await repository.DeactivateCustomerAsync(updated.Id, updated.Revision);
        Assert.IsFalse(deactivated.IsActive);
        Assert.IsFalse((await repository.GetCustomerAsync(updated.Id))!.IsActive);

        var auditRepository = new EfAuditLogRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));
        await new AuditLogService(auditRepository).RecordCustomerStatementReadAsync(new CustomerStatementReadRequest(updated.Id,
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), "  statement-trace  "));
        var statementRead = (await auditRepository.GetPageAsync(new AuditLogFilter(1, 10,
            "CustomerStatement", OJunnySyS.Domain.Audit.AuditAction.SecurityEvent))).Items.Single();
        Assert.AreEqual(updated.Id, statementRead.EntityId);
        Assert.AreEqual("statement-trace", statementRead.CorrelationId);
        Assert.AreEqual("ReadSucceeded", statementRead.Result);
        Assert.AreEqual("CustomerStatementRead", statementRead.EventCode);
        CollectionAssert.AreEqual(new[] { "Desde", "Hasta" }, statementRead.ChangedFields.ToArray());
        Assert.AreEqual("2026-11-01", statementRead.ChangedValues[0].After);
        Assert.AreEqual("2026-11-30", statementRead.ChangedValues[1].After);

        var saleId = Guid.NewGuid();
        await new AuditLogService(auditRepository).RecordSaleReceiptReadAsync(new SaleReceiptReadRequest(saleId, "receipt-trace"));
        var receiptRead = (await auditRepository.GetPageAsync(new AuditLogFilter(1, 10,
            "SaleReceipt", OJunnySyS.Domain.Audit.AuditAction.SecurityEvent))).Items.Single();
        Assert.AreEqual(saleId, receiptRead.EntityId);
        Assert.AreEqual("receipt-trace", receiptRead.CorrelationId);
        Assert.AreEqual("SaleReceiptRead", receiptRead.EventCode);
        Assert.AreEqual("Ventas", receiptRead.Module);
    }

    [TestMethod]
    public async Task WarehouseTransferSearch_FindsProductBeyondFirstHundredAndFiltersStockBeforeLimit()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa traslados " + suffix, "transfer-search-" + suffix, suffix + "@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador de traslados",
            UserName = suffix + "@example.test", NormalizedUserName = (suffix + "@example.test").ToUpperInvariant(),
            Email = suffix + "@example.test", NormalizedEmail = (suffix + "@example.test").ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        var origin = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var destination = new Warehouse(tenant.Id, "NORTH", "Almacén Norte");
        var products = Enumerable.Range(1, 103).Select(number =>
            new Product(tenant.Id, $"TRANSFER-{number:000}", $"Producto {number:000}", "General", 100m, 0,
                barcode: $"0000000000{number:000}")).ToArray();
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.Add(tenant);
            db.Users.Add(user);
            db.CurrentTenantId = tenant.Id;
            db.CurrentUserId = user.Id;
            db.Warehouses.AddRange(origin, destination);
            db.Products.AddRange(products);
            db.WarehouseStocks.AddRange(products.Select((product, index) =>
                new WarehouseStock(tenant.Id, origin.Id, product.Id, index == 0 ? 0 : 5)));
            db.WarehouseStocks.Add(new WarehouseStock(tenant.Id, destination.Id, products[0].Id, 2));
            await db.SaveChangesAsync();
        }

        var factory = new CustomerCatalogTestContextFactory(options);
        var tenantContext = new CustomerCatalogTestTenantContext(tenant.Id, user.Id);
        var repository = new EfProductCatalogRepository(factory, tenantContext, new TenantAccessGuard(factory, new CustomerCatalogTestClock()),
            NullLogger<EfProductCatalogRepository>.Instance);

        var firstPage = await repository.SearchProductsInWarehouseAsync(null, origin.Id, inStockOnly: true);
        Assert.HasCount(100, firstPage);
        Assert.IsTrue(firstPage.All(product => product.WarehouseStock == 5));
        Assert.IsFalse(firstPage.Any(product => product.Product.Id == products[^1].Id));
        var result = await repository.SearchProductsInWarehouseAsync(products[^1].Barcode!, origin.Id, inStockOnly: true);
        Assert.AreEqual(products[^1].Id, result.Single().Product.Id);
        Assert.AreEqual(5, result.Single().WarehouseStock);
        Assert.IsEmpty(await repository.SearchProductsInWarehouseAsync(products[0].Sku, origin.Id, inStockOnly: true));
        Assert.AreEqual(0, (await repository.SearchProductsInWarehouseAsync(products[0].Sku, origin.Id)).Single().WarehouseStock);
        Assert.IsEmpty(await repository.SearchProductsInWarehouseAsync(products[^1].Sku, destination.Id, inStockOnly: true));
    }

    [TestMethod]
    public async Task ProductCatalogAndDashboard_PaginateMaintainAndCountTenantRecords()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa dashboard " + suffix, "dashboard-catalog-" + suffix, "dashboard-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa dashboard " + suffix, "dashboard-catalog-other-" + suffix, "dashboard-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador dashboard",
            UserName = "dashboard-user-" + suffix + "@example.test", NormalizedUserName = ("dashboard-user-" + suffix + "@example.test").ToUpperInvariant(),
            Email = "dashboard-user-" + suffix + "@example.test", NormalizedEmail = ("dashboard-user-" + suffix + "@example.test").ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        const int productCount = 125;
        const int customerCount = 125;
        var mainWarehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.Add(tenant);
            db.Users.Add(user);
            db.CurrentTenantId = tenant.Id;
            db.CurrentUserId = user.Id;
            db.Warehouses.Add(mainWarehouse);
            db.Products.AddRange(Enumerable.Range(1, productCount).Select(number => new Product(tenant.Id,
                $"SKU-{number:000}-{suffix[..6]}", $"Producto {number:000}", "General", 100m, 0)));
            db.Customers.AddRange(Enumerable.Range(1, customerCount).Select(number => new Customer(tenant.Id,
                $"Cliente {number:000}", "Prueba", $"dashboard-{number:000}-{suffix}@example.test", $"809{number:07}")));
            await db.SaveChangesAsync();
        }
        await using (var otherDb = new StoreDbContext(options))
        {
            otherDb.CurrentTenantId = otherTenant.Id;
            otherDb.Tenants.Add(otherTenant);
            await otherDb.SaveChangesAsync();
            otherDb.Products.Add(new Product(otherTenant.Id, $"SKU-OTHER-{suffix[..6]}", "Producto ajeno", "General", 100m, 0));
            await otherDb.SaveChangesAsync();
        }

        var clock = new CustomerCatalogTestClock();
        var tenantContext = new CustomerCatalogTestTenantContext(tenant.Id, user.Id);
        var factory = new CustomerCatalogTestContextFactory(options);
        var accessGuard = new TenantAccessGuard(factory, clock);
        var repository = new EfSalesRepository(factory, tenantContext, accessGuard, clock);
        var productCatalog = new EfProductCatalogRepository(factory, tenantContext, accessGuard, NullLogger<EfProductCatalogRepository>.Instance);
        var productPage = await productCatalog.GetProductsPageAsync(null, includeInactive: false, page: 1, pageSize: 25);
        Assert.AreEqual(productCount, await productCatalog.CountProductsAsync(null, includeInactive: false));
        Assert.AreEqual(25, productPage.Count);
        var customerRepository = new EfCustomerRepository(factory, tenantContext, accessGuard);
        var purchaseOrders = new EfPurchaseOrderRepository(factory, tenantContext, accessGuard, clock, NullLogger<EfPurchaseOrderRepository>.Instance);
        var cashSessions = new EfCashSessionRepository(factory, tenantContext, accessGuard, clock);
        var receivables = new EfReceivablesRepository(factory, tenantContext, accessGuard, clock);
        var dashboard = await new StoreService(repository, cashSessions, purchaseOrders, receivables, productCatalog, customerRepository, clock).GetDashboardAsync();

        Assert.AreEqual(customerCount, dashboard.ActiveCustomers);
        Assert.AreEqual(productCount, dashboard.LowStockProducts);

        var createdProduct = await productCatalog.CreateProductAsync($"SKU-NEW-{suffix[..6]}", "Producto de prueba", "General", 125m, 3, null);
        var variant = await productCatalog.CreateProductAsync($"SKU-VAR-{suffix[..6]}", "Camiseta", "Ropa", 850m, 2, null,
            variantFamily: "Camiseta deportiva", variantLabel: "Azul · Talla M");
        Assert.AreEqual(variant.Id, (await productCatalog.SearchProductsAsync("Talla M")).Single().Id);
        await Assert.ThrowsExactlyAsync<DomainException>(() => productCatalog.CreateProductAsync($"SKU-VAR-DUP-{suffix[..6]}", "Camiseta", "Ropa", 850m, 0, null,
            variantFamily: "Camiseta deportiva", variantLabel: "Azul · Talla M"));
        Assert.AreEqual(0, await productCatalog.CountProductsAsync("Producto ajeno", includeInactive: true));
        var warehouseProducts = await productCatalog.SearchProductsInWarehouseAsync(createdProduct.Sku, mainWarehouse.Id);
        Assert.AreEqual(createdProduct.Id, warehouseProducts.Single().Product.Id);
        Assert.AreEqual(3, warehouseProducts.Single().WarehouseStock);
        var updatedProduct = await productCatalog.UpdateProductAsync(createdProduct.Id,
            new UpdateProductRequest(createdProduct.Sku, "Producto actualizado", "General", 130m, null, createdProduct.Revision));
        Assert.AreEqual("Producto actualizado", updatedProduct.Name);
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => productCatalog.UpdateProductAsync(createdProduct.Id,
            new UpdateProductRequest(createdProduct.Sku, "Edición obsoleta", "General", 130m, null, createdProduct.Revision)));
        ProductImportRow[] importRows =
        [
            new(2, createdProduct.Sku, "Producto importado", "Bebidas", "Café", 150m, null, null),
            new(3, $"SKU-BULK-{suffix[..6]}", "Producto en lote", "Bebidas", "Té", 80m, $"BAR-BULK-{suffix[..6]}", .18m)
        ];
        var importPreview = await productCatalog.PreviewProductImportAsync(importRows);
        Assert.AreEqual(1, importPreview.UpdateCount);
        Assert.AreEqual(1, importPreview.CreateCount);
        Assert.IsTrue(importPreview.CanImport);
        var importResult = await productCatalog.ImportProductsAsync(importRows);
        Assert.AreEqual(1, importResult.Created);
        Assert.AreEqual(1, importResult.Updated);
        var bulkCreated = (await productCatalog.SearchProductsAsync($"SKU-BULK-{suffix[..6]}")).Single();
        Assert.AreEqual("Bebidas / Té", bulkCreated.Category);
        Assert.AreEqual(0, bulkCreated.StockOnHand);
        var importedExisting = (await productCatalog.SearchProductsAsync(createdProduct.Sku)).Single();
        Assert.AreEqual("Producto importado", importedExisting.Name);
        Assert.AreEqual(150m, importedExisting.UnitPrice);
        Assert.AreEqual(3, importedExisting.StockOnHand);
        await Assert.ThrowsExactlyAsync<DomainException>(() => productCatalog.ImportProductsAsync([
            new(2, $"SKU-ROLLBACK-{suffix[..6]}", "No debe guardarse", "General", null, 10m, null, null),
            new(3, $"SKU-ROLLBACK-{suffix[..6]}", "Duplicado", "General", null, 11m, null, null)
        ]));
        Assert.AreEqual(0, await productCatalog.CountProductsAsync($"SKU-ROLLBACK-{suffix[..6]}", includeInactive: true));
        var deactivatedProduct = await productCatalog.SetProductActiveAsync(importedExisting.Id,
            new SetProductActiveRequest(false, importedExisting.Revision));
        Assert.IsFalse(deactivatedProduct.IsActive);
        Assert.AreEqual(0, await productCatalog.CountProductsAsync(createdProduct.Sku, includeInactive: false));
        Assert.AreEqual(1, await productCatalog.CountProductsAsync(createdProduct.Sku, includeInactive: true));

        var auditRepository = new EfAuditLogRepository(factory, tenantContext, accessGuard);
        await auditRepository.RecordReportExportAsync(new ReportExportRequest(ReportExportType.Sales,
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), HasWarehouseFilter: true, HasDocumentFilter: true));
        await auditRepository.RecordReportExportAsync(new ReportExportRequest(ReportExportType.DesignerPreview,
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)));
        var exports = await auditRepository.GetReportExportPageAsync(1, 10);
        var export = exports.Items.Single(x => x.EventCode == nameof(ReportExportType.Sales));
        Assert.AreEqual("Operador dashboard", export.ActorName);
        Assert.AreEqual("2026-11-01", export.ChangedValues.Single(x => x.Field == "Desde").After);
        Assert.AreEqual("Filtrado", export.ChangedValues.Single(x => x.Field == "Almacén").After);
        Assert.AreEqual("Todos", export.ChangedValues.Single(x => x.Field == "Vendedor").After);
        var designerExport = exports.Items.Single(x => x.EventCode == nameof(ReportExportType.DesignerPreview));
        Assert.AreEqual("Reportes", designerExport.Module);
        Assert.AreEqual("2026-11-30", designerExport.ChangedValues.Single(x => x.Field == "Hasta").After);

        await new AuditLogService(auditRepository).RecordReportReadAsync(new ReportReadRequest(ReportExportType.Sales,
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), HasWarehouseFilter: true,
            HasDocumentFilter: true, CorrelationId: "  sales-report-trace  "));
        var read = (await auditRepository.GetPageAsync(new AuditLogFilter(1, 10,
            "ReportRead", OJunnySyS.Domain.Audit.AuditAction.SecurityEvent))).Items.Single();
        Assert.AreEqual("ReadSucceeded", read.Result);
        Assert.AreEqual("sales-report-trace", read.CorrelationId);
        Assert.AreEqual("2026-11-01", read.ChangedValues.Single(x => x.Field == "Desde").After);
        Assert.AreEqual("Filtrado", read.ChangedValues.Single(x => x.Field == "Almacén").After);
        Assert.AreEqual("Filtrado", read.ChangedValues.Single(x => x.Field == "Documento").After);
    }

    [TestMethod]
    public async Task SupplierRepository_PaginatesMaintainsRecordsAndEnforcesTenantIsolation()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa proveedores " + suffix, "supplier-test-" + suffix, "supplier-test-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa proveedores " + suffix, "supplier-other-" + suffix, "supplier-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), TenantId = tenant.Id, DisplayName = "Operador proveedores",
            UserName = "supplier-user-" + suffix + "@example.test", NormalizedUserName = ("supplier-user-" + suffix + "@example.test").ToUpperInvariant(),
            Email = "supplier-user-" + suffix + "@example.test", NormalizedEmail = ("supplier-user-" + suffix + "@example.test").ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString()
        };

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Tenants.AddRange(tenant, otherTenant);
            db.Users.Add(user);
            db.CurrentTenantId = tenant.Id;
            db.Suppliers.AddRange(Enumerable.Range(1, 31).Select(number =>
                new Supplier(tenant.Id, $"Proveedor {number:00} Prueba", $"TAX-{number:00}-{suffix}", $"supplier-{number:00}-{suffix}@example.test", $"809555{number:04}", null)));
            await db.SaveChangesAsync();
        }
        await using (var otherDb = new StoreDbContext(options))
        {
            otherDb.CurrentTenantId = otherTenant.Id;
            otherDb.Suppliers.Add(new Supplier(otherTenant.Id, "Proveedor privado", "PRIVATE-" + suffix, "private-supplier-" + suffix + "@example.test", "8095559999", null));
            await otherDb.SaveChangesAsync();
        }

        var clock = new CustomerCatalogTestClock();
        var tenantContext = new CustomerCatalogTestTenantContext(tenant.Id, user.Id);
        var factory = new CustomerCatalogTestContextFactory(options);
        var repository = new EfSupplierRepository(factory, tenantContext, new TenantAccessGuard(factory, clock));
        var firstPage = await repository.GetSuppliersPageAsync(null, includeInactive: false, page: 1, pageSize: 25);
        var secondPage = await repository.GetSuppliersPageAsync(null, includeInactive: false, page: 2, pageSize: 25);
        Assert.AreEqual(31, await repository.CountSuppliersAsync(null, includeInactive: false));
        Assert.AreEqual(25, firstPage.Count);
        Assert.AreEqual(6, secondPage.Count);
        Assert.AreEqual(0, await repository.CountSuppliersAsync("Proveedor privado", includeInactive: true));

        var created = await repository.CreateSupplierAsync(new CreateSupplierRequest("Nuevo proveedor", "NEW-" + suffix, "new-supplier-" + suffix + "@example.test", "8095551212", null));
        var updated = await repository.UpdateSupplierAsync(created.Id,
            new UpdateSupplierRequest("Proveedor actualizado", created.TaxIdentifier, created.Email, created.Phone, created.Notes, created.Revision));
        await Assert.ThrowsExactlyAsync<ConcurrencyConflictException>(() => repository.UpdateSupplierAsync(created.Id,
            new UpdateSupplierRequest("Conflicto", created.TaxIdentifier, created.Email, created.Phone, created.Notes, created.Revision)));
        var inactive = await repository.SetSupplierActiveAsync(updated.Id, new SetSupplierActiveRequest(false, updated.Revision));
        Assert.IsFalse(inactive.IsActive);
        Assert.AreEqual(1, await repository.CountSuppliersAsync("Proveedor actualizado", includeInactive: true));
    }

    private sealed class CustomerCatalogTestContextFactory(DbContextOptions<StoreDbContext> options) : IDbContextFactory<StoreDbContext>
    {
        public StoreDbContext CreateDbContext() => new(options);
        public Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class CustomerCatalogTestTenantContext(Guid tenantId, Guid userId) : ITenantContext
    {
        public Guid? CurrentTenantId { get; private set; } = tenantId;
        public Guid? CurrentUserId => userId;
        public Guid GetRequiredTenantId() => CurrentTenantId ?? throw new TenantAccessException("Test tenant missing.");
        public void SetTenantId(Guid? value) => CurrentTenantId = value;
    }

    private sealed class CustomerCatalogTestClock : IBusinessClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public DateTimeOffset ToBusinessTime(DateTimeOffset instant) => instant;
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) CurrentBusinessDayUtc => GetUtcRange(DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.FromDateTime(DateTime.UtcNow));
        public (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly from, DateOnly to) =>
            (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
