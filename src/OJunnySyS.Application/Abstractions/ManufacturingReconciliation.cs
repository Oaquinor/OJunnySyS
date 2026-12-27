using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;

namespace OJunnySyS.Application.Abstractions;

public sealed record ManufacturingCostLine(Guid ProductId, bool Receipt, decimal ExpectedDelta,
    decimal? UnitCost, IReadOnlyList<InventoryMovement> Movements, string? Issue)
{
    public decimal? Amount => Movements.Count == 1 ? Math.Abs(Movements[0].QuantityDelta) * UnitCost : null;
}

public sealed record ManufacturingReconciliation(IReadOnlyList<ManufacturingCostLine> Lines,
    decimal? Consumed, decimal? Received, decimal? Difference)
{
    public bool Balanced => Difference == 0 && Lines.All(x => x.Issue == null);

    public static ManufacturingReconciliation Compare(ManufacturingOrder order, IReadOnlyList<InventoryMovement> movements)
    {
        if (order.ExecutedAtUtc is null) throw new DomainException("Ejecuta la orden antes de conciliar.");
        if (movements.Any(x => x.TenantId != order.TenantId || x.Reference != order.Reference))
            throw new DomainException("Movimientos ajenos a la orden.");

        var usage = order.Usage();
        var expected = order.Materials().ToDictionary(x => x.ProductId, x => -x.Quantity);
        expected.Add(order.ProductId, order.Quantity);
        var byProduct = movements.ToLookup(x => x.ProductId);
        var lines = new List<ManufacturingCostLine>();
        foreach (var id in expected.Keys.Union(byProduct.Select(x => x.Key)).Union(usage.Select(x => x.ProductId)))
        {
            var receipt = id == order.ProductId;
            var kind = receipt ? InventoryMovementType.ManufacturingReceipt : InventoryMovementType.ManufacturingIssue;
            var rows = byProduct[id].ToArray();
            var costs = usage.Where(x => x.ProductId == id).ToArray();
            var unit = receipt ? order.UnitCost : costs.Length == 1 ? costs[0].UnitCost : (decimal?)null;
            var issue = !expected.TryGetValue(id, out var delta) ? "Producto fuera de la orden"
                : rows.Length == 0 ? "Falta movimiento"
                : rows.Length > 1 ? "Movimientos duplicados"
                : rows[0].WarehouseId != order.WarehouseId ? "Almacén distinto"
                : rows[0].Type != kind ? "Tipo de movimiento distinto"
                : rows[0].QuantityDelta != delta ? "Cantidad distinta"
                : unit is null or <= 0 || (receipt ? costs.Length != 0 : costs[0].Quantity != -delta)
                    ? "Costo o consumo sin respaldo" : null;
            lines.Add(new(id, receipt, delta, unit, rows, issue));
        }

        if (lines.Any(x => x.Issue != null)) return new(lines, null, null, null);
        // Round only the lot totals, as in ManufacturingOrder.Complete.
        var consumed = decimal.Round(lines.Where(x => !x.Receipt).Sum(x => x.Amount!.Value), 2, MidpointRounding.AwayFromZero);
        var received = decimal.Round(lines.Single(x => x.Receipt).Amount!.Value, 2, MidpointRounding.AwayFromZero);
        return new(lines, consumed, received, received - consumed);
    }
}
