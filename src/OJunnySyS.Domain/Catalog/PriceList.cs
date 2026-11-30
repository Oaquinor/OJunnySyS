using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Catalog;

public sealed class PriceList : TenantEntity
{
    private PriceList() { }

    public PriceList(Guid tenantId, string name, string? description = null) : base(tenantId)
    {
        Rename(name, description);
        IsActive = true;
    }

    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public long Revision { get; private set; }

    public void Rename(string name, string? description, long? expectedRevision = null)
    {
        EnsureRevision(expectedRevision);
        var normalized = name?.Trim() ?? string.Empty;
        var details = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (normalized.Length is < 2 or > 80) throw new DomainException("El nombre de la lista debe tener entre 2 y 80 caracteres.");
        if (details?.Length > 240) throw new DomainException("La descripción de la lista no puede superar 240 caracteres.");
        Name = normalized;
        NormalizedName = normalized.ToUpperInvariant();
        Description = details;
        AdvanceRevision();
    }

    public void SetActive(bool isActive, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (IsActive == isActive) return;
        IsActive = isActive;
        AdvanceRevision();
    }

    public void Touch(long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        AdvanceRevision();
    }

    private void EnsureRevision(long? expectedRevision)
    {
        if (expectedRevision is not null && Revision != expectedRevision)
            throw new ConcurrencyConflictException("La lista de precios cambió en otra sesión. Recarga antes de guardar.");
    }

    private void AdvanceRevision()
    {
        Revision = checked(Revision + 1);
        MarkUpdated();
    }
}

public sealed class ProductPrice : TenantEntity
{
    private ProductPrice() { }

    public ProductPrice(Guid tenantId, Guid priceListId, Guid productId, decimal unitPrice) : base(tenantId)
    {
        if (priceListId == Guid.Empty || productId == Guid.Empty) throw new DomainException("Selecciona una lista y un producto válidos.");
        PriceListId = priceListId;
        ProductId = productId;
        SetUnitPrice(unitPrice);
    }

    public Guid PriceListId { get; private set; }
    public Guid ProductId { get; private set; }
    public decimal UnitPrice { get; private set; }

    public void SetUnitPrice(decimal unitPrice)
    {
        if (unitPrice is < 0 or > 9999999999.99m) throw new DomainException("El precio debe estar entre 0 y 9,999,999,999.99.");
        UnitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        MarkUpdated();
    }
}
