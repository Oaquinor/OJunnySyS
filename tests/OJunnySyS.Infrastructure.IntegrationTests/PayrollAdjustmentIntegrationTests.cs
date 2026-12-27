using Microsoft.EntityFrameworkCore;
using OJunnySyS.Domain.HumanResources;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PayrollAdjustmentIntegrationTests
{
    [TestMethod]
    public async Task Adjustment_lines_persist_with_tenant_scope_and_calculated_totals()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");
        var options = new DbContextOptionsBuilder<StoreDbContext>().UseMySQL(connectionString!).Options;
        var suffix = Guid.NewGuid().ToString("N");
        var tenant = new Tenant("Empresa nómina " + suffix, "payroll-" + suffix,
            "payroll-" + suffix + "@example.test", "America/Santo_Domingo");
        var otherTenant = new Tenant("Otra empresa nómina " + suffix, "payroll-other-" + suffix,
            "payroll-other-" + suffix + "@example.test", "America/Santo_Domingo");
        var employee = new PayrollEmployee(tenant.Id, "PAY-" + suffix[..8], "Persona de prueba", 100m);
        var period = new PayrollAccrual(employee, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15),
            10, 25m, 20m, Guid.NewGuid());
        period.AddAdjustment(PayrollAdjustmentType.Earning, "Turno extra", 10m);
        period.AddAdjustment(PayrollAdjustmentType.Deduction, "Anticipo manual", 5m);

        await using (var db = new StoreDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.CurrentTenantId = tenant.Id;
            db.Tenants.AddRange(tenant, otherTenant);
            db.PayrollEmployees.Add(employee);
            db.PayrollAccruals.Add(period);
            await db.SaveChangesAsync();
        }

        await using (var db = new StoreDbContext(options))
        {
            db.CurrentTenantId = tenant.Id;
            var saved = await db.PayrollAccruals.AsNoTracking().Include(x => x.Adjustments).SingleAsync(x => x.Id == period.Id);
            // 100 × 10 días + bono legacy 25 + ingreso detallado 10; deducciones 20 + 5.
            Assert.AreEqual(1035m, saved.Gross);
            Assert.AreEqual(25m, saved.TotalDeduction);
            Assert.AreEqual(1010m, saved.Net);
            Assert.AreEqual(2, saved.Adjustments.Count);
            CollectionAssert.AreEquivalent(new[] { "Turno extra", "Anticipo manual" }, saved.Adjustments.Select(x => x.Description).ToArray());
        }

        await using (var db = new StoreDbContext(options))
        {
            db.CurrentTenantId = otherTenant.Id;
            Assert.AreEqual(0, await db.PayrollAccruals.Include(x => x.Adjustments).CountAsync());
            Assert.AreEqual(0, await db.PayrollAdjustments.CountAsync());
        }
    }
}
