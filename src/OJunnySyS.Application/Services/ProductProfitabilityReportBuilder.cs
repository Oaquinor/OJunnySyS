using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Services;

public static class ProductProfitabilityReportBuilder
{
    public static ProductProfitabilityReportDto Build(DateOnly from, DateOnly to, DateTimeOffset startUtc,
        DateTimeOffset endUtc, IReadOnlyCollection<Sale> sales)
    {
        var completed = sales.Where(sale => sale.Status == SaleStatus.Completed).ToArray();
        var issued = completed.Where(sale => sale.CreatedAtUtc >= startUtc && sale.CreatedAtUtc < endUtc).ToArray();
        var returns = completed.SelectMany(sale => sale.Returns
            .Where(credit => credit.CreatedAtUtc >= startUtc && credit.CreatedAtUtc < endUtc)
            .SelectMany(credit => credit.Lines.Select(line => (Sale: sale, Credit: credit, Line: line)))).ToArray();

        var movements = issued.SelectMany(sale => sale.Lines.Select(line => new ProductMovement(
                sale.Id, line.ProductId, line.Sku, line.ProductName, line.Quantity, 0, line.LineTotal,
                line.CostTotal, line.UncostedQuantity)))
            .Concat(returns.Select(item => new ProductMovement(item.Sale.Id, item.Line.ProductId, item.Line.Sku,
                item.Line.ProductName, 0, item.Line.Quantity, -item.Line.LineTotal, -item.Line.CostTotal,
                -item.Line.UncostedQuantity)))
            .GroupBy(movement => new { movement.ProductId, movement.Sku, movement.ProductName })
            .Select(group =>
            {
                var revenue = group.Sum(item => item.Revenue);
                var cost = group.Sum(item => item.Cost);
                var grossProfit = revenue - cost;
                return new ProductProfitabilityLine(group.Key.ProductId, group.Key.Sku, group.Key.ProductName,
                    group.Select(item => item.SaleId).Distinct().Count(), group.Sum(item => item.UnitsSold),
                    group.Sum(item => item.UnitsReturned), group.Sum(item => item.UnitsSold - item.UnitsReturned),
                    revenue, cost, grossProfit,
                    revenue > 0m && group.Sum(item => item.UncostedUnits) == 0
                        ? decimal.Round(grossProfit / revenue * 100m, 2, MidpointRounding.AwayFromZero)
                        : null,
                    group.Sum(item => item.UncostedUnits));
            })
            .Where(item => item.NetRevenue != 0m || item.NetUnits != 0)
            .OrderByDescending(item => item.GrossProfit)
            .ThenBy(item => item.ProductName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new ProductProfitabilityReportDto(from, to, movements.Length,
            issued.SelectMany(sale => sale.Lines).Sum(line => line.Quantity),
            returns.Sum(item => item.Line.Quantity), movements.Sum(item => item.NetRevenue),
            movements.Sum(item => item.KnownCostOfGoods), movements.Sum(item => item.GrossProfit),
            movements.Sum(item => item.UncostedUnits), movements);
    }

    private sealed record ProductMovement(Guid SaleId, Guid ProductId, string Sku, string ProductName,
        decimal UnitsSold, decimal UnitsReturned, decimal Revenue, decimal Cost, decimal UncostedUnits);
}
