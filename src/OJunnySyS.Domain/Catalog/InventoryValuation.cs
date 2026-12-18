using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Catalog;

public static class InventoryValuation
{
    public static decimal AverageAfterReceipt(decimal costedStock, decimal unitCost,
        decimal received, decimal incomingCost)
    {
        if (costedStock < 0m || received <= 0m || unitCost < 0m || incomingCost < 0m)
            throw new DomainException("Las cantidades o costos del promedio no son válidos.");
        return decimal.Round((costedStock * unitCost + received * incomingCost) /
            (costedStock + received), 4, MidpointRounding.AwayFromZero);
    }
}
