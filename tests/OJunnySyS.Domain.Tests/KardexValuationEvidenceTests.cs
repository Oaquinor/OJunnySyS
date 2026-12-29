using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Purchasing;
namespace OJunnySyS.Domain.Tests;
[TestClass]
public sealed class KardexValuationEvidenceTests
{
    private static InventoryMovement Create(decimal? cost = null, decimal? units = null, decimal? amount = null, Guid? source = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), InventoryMovementType.Sale, -3m, 5m, "Prueba", Guid.NewGuid(), cost, units, amount, source);
    [TestMethod] public void Historical_and_unknown_cost_are_null() { var movement = Create(); Assert.IsNull(movement.UnitCostSnapshot); Assert.IsNull(movement.CostedQuantitySnapshot); Assert.IsNull(movement.ValuationAmountSnapshot); }
    [TestMethod] public void Confirmed_zero_is_not_unknown() { var movement = Create(0m, 3m, 0m); Assert.AreEqual(0m, movement.ValuationAmountSnapshot); Assert.AreEqual(3m, movement.CostedQuantitySnapshot); }
    [TestMethod] public void Source_rounding_and_partial_cost_are_preserved() { var id = Guid.NewGuid(); var movement = Create(1.2345m, 2m, 2.46m, id); Assert.AreEqual(2.46m, movement.ValuationAmountSnapshot); Assert.AreEqual(2m, movement.CostedQuantitySnapshot); Assert.AreEqual(id, movement.SourceDocumentId); }
    [TestMethod] public void Invalid_partial_snapshot_is_rejected() => Assert.ThrowsExactly<DomainException>(() => Create(1m, null, 1m));
    [TestMethod] public void Invalid_quantities_and_precision_are_rejected() { Assert.ThrowsExactly<DomainException>(() => Create(1m, 4m, 4m)); Assert.ThrowsExactly<DomainException>(() => Create(0.00001m, 1m, 0m)); Assert.ThrowsExactly<DomainException>(() => Create(1m, 0m, 1m)); Assert.ThrowsExactly<DomainException>(() => Create(1m, 1m, -1m)); }
    [TestMethod] public void Source_is_assigned_only_once() { var movement = Create(2m, 1m, 2m); var id = Guid.NewGuid(); movement.LinkSourceDocument(id); Assert.AreEqual(id, movement.SourceDocumentId); Assert.ThrowsExactly<DomainException>(() => movement.LinkSourceDocument(Guid.NewGuid())); }
}
