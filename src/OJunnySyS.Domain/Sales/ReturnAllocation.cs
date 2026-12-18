using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Sales;

/// <summary>Proratea importes históricos ya descontados, sin recalcular impuestos con la tarifa actual.</summary>
public static class ReturnAllocation
{
    public static (decimal Subtotal, decimal Tax) Cumulative(
        decimal sold, decimal returned, decimal subtotal, decimal tax)
    {
        InventoryQuantity.Validate(sold);
        InventoryQuantity.Validate(returned);
        if (sold <= 0 || returned < 0 || returned > sold)
            throw new DomainException("La cantidad devuelta debe estar entre cero y la cantidad vendida.");

        decimal Share(decimal amount) =>
            decimal.Round(amount * returned / sold, 2, MidpointRounding.AwayFromZero);
        return (Share(subtotal), Share(tax));
    }
}
