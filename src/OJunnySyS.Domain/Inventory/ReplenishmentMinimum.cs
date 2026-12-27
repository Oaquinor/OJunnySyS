using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Inventory;

public sealed class ReplenishmentMinimum : TenantEntity
{
    private ReplenishmentMinimum() { }

    public ReplenishmentMinimum(Guid tenantId, Guid warehouseId, Guid productId, decimal minimum) : base(tenantId)
    {
        WarehouseId = warehouseId;
        ProductId = productId;
        SetMinimum(minimum);
    }

    public Guid WarehouseId { get; private set; }
    public Guid ProductId { get; private set; }
    public decimal Minimum { get; private set; }

    public void SetMinimum(decimal value)
    {
        if (value is < 0 or > 100000 || decimal.Round(value, 4) != value)
            throw new DomainException("Indica entre 0 y 100000 unidades con hasta cuatro decimales.");
        Minimum = value;
    }
}
