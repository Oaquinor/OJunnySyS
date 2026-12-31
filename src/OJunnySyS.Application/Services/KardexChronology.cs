using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

/// <summary>Reconciles movements with an identical persisted time, without changing their recorded values.</summary>
public static class KardexChronology
{
    // For a tied group with a nonzero net change the first balance has one excess departure,
    // the last one excess arrival. All the intermediate balances cancel, including cycles.
    public static decimal ClosingOfChangingGroup(IReadOnlyList<InventoryKardexMovement> group)
    {
        if (group.Count == 1) return group[0].BalanceAfter;
        var net = new Dictionary<decimal, int>();
        foreach (var row in group)
        {
            var from = row.BalanceAfter - row.QuantityDelta;
            net[from] = net.GetValueOrDefault(from) + 1;
            net[row.BalanceAfter] = net.GetValueOrDefault(row.BalanceAfter) - 1;
        }
        var ends = net.Where(x => x.Value != 0).ToArray();
        if (ends.Length != 2 || !ends.Any(x => x.Value == 1)) throw Inconsistent();
        var start = ends.Single(x => x.Value == 1).Key;
        return Reconcile(group, start)[^1].BalanceAfter;
    }

    // Iterative Euler trail. An arbitrary ID order cannot determine the sequence.
    // Within a tie, use all movements once, in a stable balance-compatible order.
    public static IReadOnlyList<InventoryKardexMovement> Reconcile(
        IReadOnlyList<InventoryKardexMovement> group, decimal opening)
    {
        if (group.Count < 2) return group;
        var outgoing = new Dictionary<decimal, Queue<InventoryKardexMovement>>();
        foreach (var row in group.OrderBy(x => x.Id))
        {
            if (row.OccurredAtUtc != group[0].OccurredAtUtc) throw Inconsistent();
            var source = row.BalanceAfter - row.QuantityDelta;
            if (!outgoing.TryGetValue(source, out var list)) outgoing[source] = list = new();
            list.Enqueue(row);
        }

        var path = new Stack<InventoryKardexMovement>();
        var entries = new InventoryKardexMovement[group.Count];
        var i = entries.Length;
        var cursor = opening;
        while (true)
        {
            if (outgoing.TryGetValue(cursor, out var edges) && edges.TryDequeue(out var next))
            {
                path.Push(next);
                cursor = next.BalanceAfter;
            }
            else if (path.TryPop(out var row))
            {
                entries[--i] = row;
                cursor = row.BalanceAfter - row.QuantityDelta;
            }
            else break;
        }
        if (i != 0) throw Inconsistent();
        cursor = opening;
        foreach (var row in entries)
        {
            if (cursor + row.QuantityDelta != row.BalanceAfter) throw Inconsistent();
            cursor = row.BalanceAfter;
        }
        return entries;
    }

    private static DomainException Inconsistent() =>
        new("Hay movimientos simultáneos que no concilian. Revisa las existencias y los documentos de origen.");
}
