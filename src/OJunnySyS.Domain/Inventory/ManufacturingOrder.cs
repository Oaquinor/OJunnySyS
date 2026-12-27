using System.Text.Json;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Inventory;

public sealed record MaterialRequirement(Guid ProductId, decimal Quantity);
public sealed record MaterialUsage(Guid ProductId, decimal Quantity, decimal UnitCost)
{
    public decimal Cost => Quantity * UnitCost;
}

public sealed class ManufacturingOrder : TenantEntity
{
    private ManufacturingOrder() { }

    public ManufacturingOrder(Guid tenant, Guid id, Guid creator, Guid warehouse, Guid output,
        decimal quantity, IReadOnlyList<MaterialRequirement> materials) : base(tenant)
    {
        InventoryQuantity.Validate(quantity);
        if (id == Guid.Empty || creator == Guid.Empty || warehouse == Guid.Empty || output == Guid.Empty || quantity <= 0)
            throw new DomainException("Selecciona almacén, producto terminado y cantidad positiva.");
        if (materials.Count is < 1 or > 100 || materials.Any(m => m.ProductId == Guid.Empty || m.ProductId == output || m.Quantity <= 0)
            || materials.Select(m => m.ProductId).Distinct().Count() != materials.Count)
            throw new DomainException("Agrega insumos distintos del producto terminado y sin repetir.");
        foreach (var material in materials) InventoryQuantity.Validate(material.Quantity);
        Id = id;
        CreatedBy = creator;
        WarehouseId = warehouse;
        ProductId = output;
        Quantity = quantity;
        MaterialsJson = JsonSerializer.Serialize(materials);
    }

    public Guid CreatedBy { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ProductId { get; private set; }
    public decimal Quantity { get; private set; }
    public string MaterialsJson { get; private set; } = "";
    public string? UsageJson { get; private set; }
    public decimal? UnitCost { get; private set; }
    public Guid? ExecutedBy { get; private set; }
    public DateTimeOffset? ExecutedAtUtc { get; private set; }
    public string Reference => $"OF-{Id:N}";
    public MaterialRequirement[] Materials() => JsonSerializer.Deserialize<MaterialRequirement[]>(MaterialsJson)!;
    public MaterialUsage[] Usage() => UsageJson == null ? [] : JsonSerializer.Deserialize<MaterialUsage[]>(UsageJson)!;

    public void Complete(IReadOnlyList<MaterialUsage> usage, Guid actor, DateTimeOffset now)
    {
        if (ExecutedAtUtc != null || actor == Guid.Empty) throw new DomainException("Orden ya ejecutada o usuario inválido.");
        var materials = Materials();
        if (materials.Length != usage.Count || materials.Any(m => !usage.Any(u =>
            u.ProductId == m.ProductId && u.Quantity == m.Quantity && u.UnitCost > 0)))
            throw new DomainException("El consumo no coincide con la orden o faltan costos.");
        var total = usage.Sum(m => m.Cost);
        var cost = decimal.Round(total / Quantity, 4, MidpointRounding.AwayFromZero);
        if (cost is <= 0 or > 9999999999.9999m ||
            decimal.Round(cost * Quantity, 2, MidpointRounding.AwayFromZero) != decimal.Round(total, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("Revisa el tamaño del lote para conservar el costo de los insumos.");
        UnitCost = cost;
        UsageJson = JsonSerializer.Serialize(usage);
        ExecutedBy = actor;
        ExecutedAtUtc = now;
        MarkUpdated();
    }
}
