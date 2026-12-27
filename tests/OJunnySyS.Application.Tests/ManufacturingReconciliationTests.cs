using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class ManufacturingReconciliationTests
{
    private readonly Guid tenant = Guid.NewGuid(), warehouse = Guid.NewGuid(), output = Guid.NewGuid(), input = Guid.NewGuid();
    private readonly ManufacturingOrder order;
    private readonly InventoryMovement issue, receipt;

    public ManufacturingReconciliationTests()
    {
        var actor = Guid.NewGuid();
        order = new(tenant, Guid.NewGuid(), actor, warehouse, output, 1.5m, [new(input, 0.75m)]);
        order.Complete([new(input, 0.75m, 10.125m)], actor, DateTimeOffset.UtcNow);
        issue = new(tenant, input, InventoryMovementType.ManufacturingIssue, -0.75m, 1, order.Reference, warehouse);
        receipt = new(tenant, output, InventoryMovementType.ManufacturingReceipt, 1.5m, 5, order.Reference, warehouse);
    }

    [TestMethod]
    public void UsesExecutionCostsAndRoundsLot()
    {
        var report = ManufacturingReconciliation.Compare(order, [issue, receipt]);
        Assert.IsTrue(report.Balanced);
        Assert.AreEqual(7.59m, report.Consumed!.Value);
        Assert.AreEqual(0m, report.Difference!.Value);
    }

    [TestMethod]
    public void MissingOrDuplicateDoesNotDisplayFalseZero()
    {
        foreach (var moves in new InventoryMovement[][] { [issue], [issue, issue, receipt], [receipt, receipt] })
        {
            var report = ManufacturingReconciliation.Compare(order, moves);
            Assert.IsFalse(report.Balanced);
            Assert.IsNull(report.Difference);
        }
    }

    [TestMethod]
    public void RequiresExactQuantityWarehouseAndType()
    {
        foreach (var row in new InventoryMovement[] {
            new(tenant, input, InventoryMovementType.ManufacturingIssue, -0.7501m, 1, order.Reference, warehouse),
            new(tenant, input, InventoryMovementType.ManufacturingIssue, -0.75m, 1, order.Reference, Guid.NewGuid()),
            new(tenant, input, InventoryMovementType.ManufacturingReceipt, -0.75m, 1, order.Reference, warehouse) })
            Assert.IsFalse(ManufacturingReconciliation.Compare(order, [row, receipt]).Balanced);
    }

    [TestMethod]
    public void RejectsUnrelatedMovement()
    {
        var other = new InventoryMovement(Guid.NewGuid(), input, InventoryMovementType.ManufacturingIssue, -0.75m, 1, order.Reference, warehouse);
        Assert.ThrowsExactly<DomainException>(() => ManufacturingReconciliation.Compare(order, [other, receipt]));
    }
}
