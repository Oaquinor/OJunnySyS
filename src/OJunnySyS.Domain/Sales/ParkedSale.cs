using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Domain.Sales;

public enum ParkedSaleStatus { Parked, Completed, Cancelled }

/// <summary>A persisted in-progress POS cart. It does not reserve stock or create accounting entries.</summary>
public sealed class ParkedSale : TenantEntity
{
    private ParkedSale() { }
    private readonly List<ParkedSaleLine> _lines = [];

    public ParkedSale(Guid tenantId, Guid id, Guid idempotencyKey, string registerCode, Guid cashierUserId,
        Guid? customerId, string customerName, Guid? sellerUserId, string? sellerName,
        IEnumerable<ParkedSaleLine> lines, int intentSchemaVersion = 0, Guid? priceListId = null,
        string? priceListName = null, long? priceListRevision = null, PaymentMethod? paymentMethod = null,
        DateOnly? dueDate = null, string? fiscalNcfType = null, decimal? estimatedTotal = null, string? proposedSplitJson = null) : base(tenantId)
    {
        if (id == Guid.Empty || idempotencyKey == Guid.Empty || cashierUserId == Guid.Empty)
            throw new DomainException("La clave de guardado y el cajero son obligatorios.");
        Id = id;
        RegisterCode = PosRegister.NormalizeCode(registerCode);
        CashierUserId = cashierUserId;
        if (customerId == Guid.Empty || sellerUserId == Guid.Empty) throw new DomainException("El cliente o vendedor seleccionado no es válido.");
        if (customerId is null && !string.IsNullOrWhiteSpace(customerName) && !string.Equals(customerName.Trim(), "Consumidor final", StringComparison.Ordinal))
            throw new DomainException("No se puede guardar un nombre de cliente sin su referencia.");
        if (sellerUserId is null && !string.IsNullOrWhiteSpace(sellerName)) throw new DomainException("No se puede guardar un vendedor sin su referencia.");
        CustomerId = customerId;
        CustomerName = customerId is null ? "Consumidor final" : NormalizeName(customerName, "cliente", 220);
        SellerUserId = sellerUserId;
        SellerName = sellerUserId is null ? null : NormalizeName(sellerName, "vendedor", 160);
        IdempotencyKey = idempotencyKey;
        _lines.AddRange(lines ?? throw new DomainException("Agrega productos antes de guardar la venta en espera."));
        if (_lines.Count is < 1 or > 200 || _lines.Any(x => x.TenantId != tenantId || x.ParkedSaleId != Id))
            throw new DomainException("La venta en espera debe contener entre uno y 200 artículos propios de esta empresa.");
        if (_lines.Select(x => x.ProductId).Distinct().Count() != _lines.Count)
            throw new DomainException("Cada producto debe aparecer una sola vez en la venta en espera.");
        if (intentSchemaVersion is < 0 or > 1) throw new DomainException("La versión comercial de la venta en espera no es compatible.");
        if (intentSchemaVersion == 1 && (paymentMethod is null || estimatedTotal is null || estimatedTotal < 0m))
            throw new DomainException("Falta información comercial de la venta en espera.");
        if (paymentMethod == global::OJunnySyS.Domain.Sales.PaymentMethod.Credit && (customerId is null || dueDate is null))
            throw new DomainException("Una venta a crédito en espera requiere cliente y vencimiento.");
        if (paymentMethod != global::OJunnySyS.Domain.Sales.PaymentMethod.Credit && dueDate is not null)
            throw new DomainException("Solo las ventas a crédito pueden guardar vencimiento.");
        if (priceListId is null && (priceListName is not null || priceListRevision is not null))
            throw new DomainException("La lista de precios guardada no es coherente.");
        if (fiscalNcfType is not null && fiscalNcfType is not ("B01" or "B02"))
            throw new DomainException("El tipo de NCF seleccionado no es compatible con POS.");
        if (intentSchemaVersion == 1 && _lines.Any(x => x.UnitPriceSnapshot is null || x.TaxRateSnapshot is null))
            throw new DomainException("Faltan precios o impuestos para conservar la intención de venta.");
        IntentSchemaVersion = intentSchemaVersion;
        PriceListId = priceListId;
        PriceListName = priceListName;
        PriceListRevision = priceListRevision;
        PaymentMethod = paymentMethod;
        DueDate = dueDate;
        FiscalNcfType = fiscalNcfType;
        EstimatedTotal = estimatedTotal;
        ProposedSplitJson = proposedSplitJson;
        Status = ParkedSaleStatus.Parked;
    }

    public string RegisterCode { get; private set; } = "MAIN";
    public Guid CashierUserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string CustomerName { get; private set; } = "Consumidor final";
    public Guid? SellerUserId { get; private set; }
    public string? SellerName { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public ParkedSaleStatus Status { get; private set; }
    public Guid? ConvertedSaleId { get; private set; }
    public Guid? CancelledByUserId { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public long Revision { get; private set; }
    public int IntentSchemaVersion { get; private set; }
    public Guid? PriceListId { get; private set; }
    public string? PriceListName { get; private set; }
    public long? PriceListRevision { get; private set; }
    public PaymentMethod? PaymentMethod { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public string? FiscalNcfType { get; private set; }
    public string? ProposedSplitJson { get; private set; }
    public decimal? EstimatedTotal { get; private set; }
    public IReadOnlyCollection<ParkedSaleLine> Lines => _lines;

    public void Complete(Guid saleId)
    {
        if (saleId == Guid.Empty) throw new DomainException("La venta convertida no es válida.");
        if (Status != ParkedSaleStatus.Parked) throw new DomainException("Esta venta en espera ya no está disponible.");
        Status = ParkedSaleStatus.Completed;
        ConvertedSaleId = saleId;
        AdvanceRevision();
    }

    public void Cancel(Guid actorUserId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (actorUserId == Guid.Empty) throw new DomainException("El usuario que cancela es obligatorio.");
        if (Status != ParkedSaleStatus.Parked) throw new DomainException("Esta venta en espera ya no se puede cancelar.");
        Status = ParkedSaleStatus.Cancelled;
        CancelledByUserId = actorUserId;
        CancelledAtUtc = DateTimeOffset.UtcNow;
        AdvanceRevision();
    }

    private void AdvanceRevision()
    {
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    private void EnsureRevision(long expectedRevision)
    {
        if (Revision != expectedRevision) throw new ConcurrencyConflictException("La venta en espera cambió en otra terminal. Actualiza la lista antes de continuar.");
    }

    private static string NormalizeName(string? value, string field, int maxLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            throw new DomainException($"El nombre del {field} no es válido.");
        return normalized;
    }
}

public sealed class ParkedSaleLine : TenantEntity
{
    private ParkedSaleLine() { }

    public ParkedSaleLine(Guid tenantId, Guid id, Guid parkedSaleId, Guid productId, string sku, string productName,
        decimal quantity, decimal discountPercent, decimal? unitPriceSnapshot = null, decimal? taxRateSnapshot = null) : base(tenantId)
    {
        InventoryQuantity.Validate(quantity);
        if (id == Guid.Empty || parkedSaleId == Guid.Empty || productId == Guid.Empty || quantity <= 0)
            throw new DomainException("El artículo guardado y su cantidad no son válidos.");
        if (string.IsNullOrWhiteSpace(sku) || sku.Trim().Length > 40 || string.IsNullOrWhiteSpace(productName) || productName.Trim().Length > 160)
            throw new DomainException("El artículo guardado no tiene una referencia válida.");
        if (discountPercent is < 0 or > 100) throw new DomainException("El descuento debe estar entre 0 y 100 por ciento.");
        if (unitPriceSnapshot is < 0 or > 9999999999.99m || taxRateSnapshot is < 0 or > 1)
            throw new DomainException("El precio o impuesto guardado no es válido.");
        Id = id;
        ParkedSaleId = parkedSaleId;
        ProductId = productId;
        Sku = sku.Trim();
        ProductName = productName.Trim();
        Quantity = quantity;
        DiscountPercent = decimal.Round(discountPercent, 2, MidpointRounding.AwayFromZero);
        UnitPriceSnapshot = unitPriceSnapshot;
        TaxRateSnapshot = taxRateSnapshot;
    }

    public Guid ParkedSaleId { get; private set; }
    public Guid ProductId { get; private set; }
    public string Sku { get; private set; } = "";
    public string ProductName { get; private set; } = "";
    public decimal Quantity { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal? UnitPriceSnapshot { get; private set; }
    public decimal? TaxRateSnapshot { get; private set; }
}
