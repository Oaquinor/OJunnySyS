using System.Text.Json;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Restaurant;

public sealed record RecipePart(Guid ProductId, decimal Amount, decimal UnitsPerMeasure)
{
    public decimal Required(decimal portions)
    {
        if (Amount is <= 0 or > 100000 || UnitsPerMeasure is <= 0 or > 100000 ||
            decimal.Round(Amount, 4) != Amount || decimal.Round(UnitsPerMeasure, 4) != UnitsPerMeasure)
            throw new DomainException("Usa cantidades y factores positivos de hasta cuatro decimales.");
        var units = Amount * UnitsPerMeasure * portions;
        if (units <= 0 || decimal.Round(units, 4) != units || units > 9999999999m)
            throw new DomainException("La conversión requiere una cantidad de inventario válida de hasta cuatro decimales.");
        return units;
    }
}

public sealed class DiningRecipe : TenantEntity
{
    private DiningRecipe() { }
    public DiningRecipe(Guid tenantId, Guid dish, IReadOnlyList<RecipePart> parts) : base(tenantId)
    {
        if (dish == Guid.Empty || parts.Count is < 1 or > 50 ||
            parts.Any(p => p.ProductId == dish || p.ProductId == Guid.Empty) ||
            parts.Select(p => p.ProductId).Distinct().Count() != parts.Count)
            throw new DomainException("Elige de 1 a 50 insumos distintos del plato, sin repetir.");
        foreach (var part in parts) part.Required(1);
        DishId = dish;
        ActiveDishId = dish;
        PartsJson = JsonSerializer.Serialize(parts);
    }

    public Guid DishId { get; private set; }
    public Guid? ActiveDishId { get; private set; }
    public string PartsJson { get; private set; } = "";
    public RecipePart[] Parts() => JsonSerializer.Deserialize<RecipePart[]>(PartsJson)
        ?? throw new DomainException("No se pudo leer la receta.");
    public void Archive()
    {
        ActiveDishId = null;
        MarkUpdated();
    }
}
