using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Web.Presentation;

// Price comparison, never a settlement. The transaction applies advances and debt under lock.
public static class ExchangeComparison
{
    public static decimal? OriginalValue(SaleReceiptDto receipt, IReadOnlyDictionary<Guid, decimal> quantities)
    {
        if (receipt.Status != SaleStatus.Completed || quantities.Keys.Except(receipt.Lines.Select(l => l.SaleLineId)).Any()) return null;
        var prior = (receipt.Returns ?? []).SelectMany(r => r.Lines).ToLookup(l => l.SaleLineId);
        decimal total = 0;
        foreach (var line in receipt.Lines)
        {
            var selected = quantities.GetValueOrDefault(line.SaleLineId);
            if (selected == 0) continue;
            if (selected < 0 || selected > line.Quantity) return null;
            var previous = prior[line.SaleLineId];
            try
            {
                var cumulative = ReturnAllocation.Cumulative(line.Quantity, previous.Sum(l => l.Quantity) + selected,
                    line.LineTotal, line.TaxAmount);
                total += cumulative.Subtotal + cumulative.Tax - previous.Sum(l => l.LineTotal + l.TaxAmount);
            }
            catch (DomainException) { return null; }
        }
        return total;
    }

    public static decimal? Difference(decimal? original, decimal? replacement) =>
        original is >= 0 && replacement is >= 0 and <= 9999999999999999.99m
            && decimal.Round(replacement.Value, 2) == replacement.Value ? replacement - original : null;
}
