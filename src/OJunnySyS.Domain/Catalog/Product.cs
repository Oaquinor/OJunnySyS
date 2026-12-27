using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Catalog;

public sealed class Product : TenantEntity
{
    private static readonly System.Text.RegularExpressions.Regex UploadedImagePathPattern = new(
        @"\A/media/products/[a-fA-F0-9]{32}\.(?:jpg|png|webp)\z",
        System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private Product() { }

    public Product(Guid tenantId, string sku, string name, string category, decimal unitPrice, int stockOnHand, string? barcode = null, decimal? taxRateOverride = null, decimal? initialUnitCost = null, Guid? taxProfileId = null, string? imageUrl = null, Guid? productCategoryId = null, string? variantFamily = null, string? variantLabel = null) : base(tenantId)
    {
        if (string.IsNullOrWhiteSpace(sku)) throw new DomainException("El SKU es obligatorio.");
        if (sku.Trim().Length > 40) throw new DomainException("El SKU no puede superar 40 caracteres.");
        Sku = sku.Trim().ToUpperInvariant();
        ProductCategoryId = productCategoryId;
        UpdateDetails(name, category, unitPrice, barcode, taxRateOverride, taxProfileId, imageUrl, variantFamily, variantLabel);
        if (stockOnHand < 0) throw new DomainException("El inventario no puede ser negativo.");
        if (initialUnitCost is < 0 or > 9999999999.9999m) throw new DomainException("El costo unitario inicial no es válido.");
        UnitCost = decimal.Round(initialUnitCost ?? 0m, 4, MidpointRounding.AwayFromZero);
        UncostedQuantity = initialUnitCost is null ? stockOnHand : 0;
        StockOnHand = stockOnHand; IsActive = true;
    }

    public string Sku { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string Category { get; private set; } = "";
    public Guid? ProductCategoryId { get; private set; }
    public ProductCategory? ProductCategory { get; private set; }
    public string? Barcode { get; private set; }
    public string? ImageUrl { get; private set; }
    public string? VariantFamily { get; private set; }
    public string? VariantLabel { get; private set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string DisplayName => string.IsNullOrWhiteSpace(VariantLabel) ? Name : $"{Name} · {VariantLabel}";
    public decimal UnitPrice { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal UncostedQuantity { get; private set; }
    public decimal? TaxRateOverride { get; private set; }
    public Guid? TaxProfileId { get; private set; }
    public TaxProfile? TaxProfile { get; private set; }
    public decimal StockOnHand { get; private set; }
    public bool IsActive { get; private set; }
    public long Revision { get; private set; }

    public void UpdateDetails(string name, string category, decimal unitPrice, string? barcode, decimal? taxRateOverride = null, Guid? taxProfileId = null, string? imageUrl = null, string? variantFamily = null, string? variantLabel = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("El nombre del producto es obligatorio.");
        category = string.IsNullOrWhiteSpace(category) ? "General" : category;
        if (name.Trim().Length > 160 || category.Trim().Length > 80 || (barcode?.Trim().Length ?? 0) > 64) throw new DomainException("Los datos del producto superan el largo permitido.");
        if (unitPrice < 0) throw new DomainException("El precio no puede ser negativo.");
        if (taxRateOverride is < 0 or > 1) throw new DomainException("El impuesto del producto debe estar entre 0 y 100 por ciento.");
        if (taxProfileId == Guid.Empty) throw new DomainException("Selecciona un perfil de impuesto válido.");
        if (taxProfileId is not null && taxRateOverride is not null) throw new DomainException("Usa un perfil guardado o una tasa personalizada, no ambos.");
        variantFamily = string.IsNullOrWhiteSpace(variantFamily) ? null : variantFamily.Trim();
        variantLabel = string.IsNullOrWhiteSpace(variantLabel) ? null : variantLabel.Trim();
        if ((variantFamily is null) != (variantLabel is null)) throw new DomainException("La familia y la descripción de variante deben indicarse juntas.");
        if (variantFamily?.Length > 120 || variantLabel?.Length > 160) throw new DomainException("La familia admite hasta 120 caracteres y la variante hasta 160.");
        if (imageUrl?.Trim() is { Length: > 500 }) throw new DomainException("La dirección de imagen no puede superar 500 caracteres.");
        if (!string.IsNullOrWhiteSpace(imageUrl) && !IsValidImageAddress(imageUrl.Trim()))
            throw new DomainException("La imagen debe usar una URL HTTP(S) válida o una imagen cargada en el sistema.");
        Name = name.Trim(); Category = category.Trim(); UnitPrice = decimal.Round(unitPrice, 2);
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
        TaxRateOverride = taxRateOverride;
        TaxProfileId = taxProfileId;
        VariantFamily = variantFamily;
        VariantLabel = variantLabel;
        Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim(); MarkChanged();
    }

    private static bool IsValidImageAddress(string value) =>
        (Uri.TryCreate(value, UriKind.Absolute, out var imageUri) && imageUri.Scheme is "http" or "https") ||
        UploadedImagePathPattern.IsMatch(value);

    public void UpdateCatalog(string sku, string name, string category, decimal unitPrice, string? barcode, decimal? taxRateOverride = null, Guid? taxProfileId = null, string? imageUrl = null, Guid? productCategoryId = null, string? variantFamily = null, string? variantLabel = null)
    {
        if (string.IsNullOrWhiteSpace(sku) || sku.Trim().Length > 40) throw new DomainException("El SKU es obligatorio y no puede superar 40 caracteres.");
        Sku = sku.Trim().ToUpperInvariant();
        ProductCategoryId = productCategoryId;
        UpdateDetails(name, category, unitPrice, barcode, taxRateOverride, taxProfileId, imageUrl, variantFamily, variantLabel);
    }

    public void AdjustStock(decimal delta)
    {
        InventoryQuantity.Validate(delta);
        if (delta < -StockOnHand) throw new DomainException($"Inventario insuficiente para {Name}.");
        if (delta > int.MaxValue - StockOnHand) throw new DomainException($"El inventario supera el límite permitido para {Name}.");
        StockOnHand += delta; MarkChanged();
    }

    public void ApplyInventoryAdjustment(decimal quantityDelta, decimal? unitCost)
    {
        InventoryQuantity.Validate(quantityDelta);
        if (quantityDelta == 0 || quantityDelta == int.MinValue) throw new DomainException("La cantidad del ajuste no es válida.");
        if (quantityDelta < 0)
        {
            if (unitCost is not null) throw new DomainException("La disminución usa el costo promedio actual del producto.");
            ConsumeInventory(-quantityDelta);
            return;
        }
        if (unitCost is null or < 0 or > 9999999999.9999m)
            throw new DomainException("Indica un costo unitario válido para aumentar las existencias.");
        if (quantityDelta > int.MaxValue - StockOnHand) throw new DomainException($"Las existencias superan el límite permitido para {Name}.");

        if (unitCost.Value == 0m)
        {
            UncostedQuantity = checked(UncostedQuantity + quantityDelta);
        }
        else
        {
            var costedUnits = StockOnHand - UncostedQuantity;
            UnitCost = InventoryValuation.AverageAfterReceipt(costedUnits, UnitCost, quantityDelta, unitCost.Value);
        }
        StockOnHand = checked(StockOnHand + quantityDelta);
        MarkChanged();
    }

    public void ApplyPurchaseCost(decimal receivedUnits, decimal purchaseUnitCost)
    {
        InventoryQuantity.Validate(receivedUnits);
        if (receivedUnits <= 0 || purchaseUnitCost < 0)
            throw new DomainException("No se puede actualizar el costo promedio con esos valores.");
        var existingCostedUnits = StockOnHand - UncostedQuantity;
        if (receivedUnits > int.MaxValue - StockOnHand)
            throw new DomainException("La recepción supera el límite de existencias.");
        UnitCost = InventoryValuation.AverageAfterReceipt(existingCostedUnits, UnitCost, receivedUnits, purchaseUnitCost);
        MarkChanged();
    }

    public InventoryCostSnapshot ConsumeInventory(decimal quantity)
    {
        if (quantity <= 0) throw new DomainException("La cantidad a vender debe ser mayor que cero.");
        var uncostedSold = Math.Min(UncostedQuantity, quantity);
        AdjustStock(-quantity);
        UncostedQuantity -= uncostedSold;
        return new InventoryCostSnapshot(UnitCost, uncostedSold);
    }

    public void RestockReturnedInventory(decimal quantity, decimal costedQuantity, decimal returnedUnitCost)
    {
        InventoryQuantity.Validate(quantity);
        InventoryQuantity.Validate(costedQuantity);
        if (quantity <= 0 || costedQuantity < 0 || costedQuantity > quantity || returnedUnitCost < 0) throw new DomainException("La cantidad o el costo de la devolución no son válidos.");
        if (quantity > int.MaxValue - StockOnHand) throw new DomainException($"Las existencias superan el límite permitido para {Name}.");
        var currentCosted = StockOnHand - UncostedQuantity;
        if (costedQuantity > 0)
        {
            UnitCost = InventoryValuation.AverageAfterReceipt(currentCosted, UnitCost, costedQuantity, returnedUnitCost);
        }
        UncostedQuantity = checked(UncostedQuantity + quantity - costedQuantity);
        StockOnHand = checked(StockOnHand + quantity);
        MarkChanged();
    }

    public void Deactivate() { if (!IsActive) return; IsActive = false; MarkChanged(); }
    public void Reactivate() { if (IsActive) return; IsActive = true; MarkChanged(); }
    private void MarkChanged() { Revision++; MarkUpdated(); }
}

public sealed record InventoryCostSnapshot(decimal UnitCost, decimal UncostedQuantity);
