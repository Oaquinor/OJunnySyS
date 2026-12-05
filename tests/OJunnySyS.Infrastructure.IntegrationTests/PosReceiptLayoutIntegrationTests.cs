using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PosReceiptLayoutIntegrationTests
{
    [TestMethod]
    public async Task Legacy_register_without_layout_materializes_but_remains_unconfigured_in_contract()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");

        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var tenant = new Tenant("Empresa recibos", $"receipt-layout-{Guid.NewGuid():N}", "receipt-layout@example.test", "America/Santo_Domingo");
        var warehouse = new Warehouse(tenant.Id, "MAIN", "Almacén principal");
        var register = new PosRegister(tenant.Id, "MAIN", "Caja principal", warehouse.Id);

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.Add(tenant);
            db.Warehouses.Add(warehouse);
            db.PosRegisters.Add(register);
            await db.SaveChangesAsync();
        }

        await using var readDb = new StoreDbContext(options);
        readDb.CurrentTenantId = tenant.Id;
        var loaded = await readDb.PosRegisters.SingleAsync(x => x.Id == register.Id);

        Assert.IsNotNull(loaded.ReceiptLayout, "EF debe materializar siempre el owned value para evitar datos ambiguos en la tabla compartida.");
        Assert.IsFalse(loaded.ReceiptLayout.HasOverrides, "La fila histórica sin valores debe seguir representando la herencia de ajustes generales.");
        Assert.IsNull(loaded.ToDto().ReceiptLayout, "El contrato no debe mostrar un diseño vacío como una personalización activa.");
    }
}
