using System.Globalization;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Fiscal;

internal static class DgiiQuantity
{
    // The database preserves scale 4. E31, E32 and E34 permit at most two fractional digits.
    internal static string Format(decimal quantity)
    {
        if (quantity <= 0 || decimal.Round(quantity, 2, MidpointRounding.AwayFromZero) != quantity)
            throw new DomainException("La cantidad del e-CF debe ser positiva y tener hasta dos decimales. No se redondeó la operación.");
        return quantity.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
