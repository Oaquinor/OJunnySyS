using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class RestaurantStationPermissionDefaultsTests
{
    [TestMethod]
    public void AdministratorAndManagerCanPrepareBothStations()
    {
        foreach (var role in new[] { "Administrator", "Manager" })
        {
            var permissions = TenantPermissions.ForBuiltInRole(role);
            Assert.IsTrue(permissions.Contains(TenantPermissions.RestaurantKitchenPrepare), role);
            Assert.IsTrue(permissions.Contains(TenantPermissions.RestaurantBarPrepare), role);
        }
    }

    [TestMethod]
    public void CashierAndSalespersonDoNotReceiveStationPreparationByDefault()
    {
        foreach (var role in new[] { "Cashier", "Salesperson" })
        {
            var permissions = TenantPermissions.ForBuiltInRole(role);
            Assert.IsFalse(permissions.Contains(TenantPermissions.RestaurantKitchenPrepare), role);
            Assert.IsFalse(permissions.Contains(TenantPermissions.RestaurantBarPrepare), role);
        }
    }
}
