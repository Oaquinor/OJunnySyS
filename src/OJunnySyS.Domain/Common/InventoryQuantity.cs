namespace OJunnySyS.Domain.Common;

public static class InventoryQuantity
{
    public static void Validate(decimal value)
    {
        if (value < -int.MaxValue || value > int.MaxValue || decimal.Round(value, 4) != value)
            throw new DomainException("La cantidad excede el límite permitido o tiene más de cuatro decimales.");
    }
}
