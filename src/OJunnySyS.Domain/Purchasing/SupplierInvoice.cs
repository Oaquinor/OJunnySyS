using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Purchasing;

/// <summary>A supplier document matched to quantities already received and accrued on its purchase order.</summary>
public sealed class SupplierInvoice : TenantEntity
{
    private readonly List<SupplierInvoiceLine> _lines = [];
    private readonly List<SupplierInvoiceAttachment> _attachments = [];
    private SupplierInvoice() { }

    public SupplierInvoice(Guid tenantId, Guid purchaseOrderId, string purchaseOrderNumber, Guid supplierId, string supplierName,
        string invoiceNumber, DateOnly issuedOn, DateOnly? dueDate, Guid matchedByUserId,
        string? reference, IEnumerable<SupplierInvoiceLine> lines) : base(tenantId)
    {
        if (purchaseOrderId == Guid.Empty || string.IsNullOrWhiteSpace(purchaseOrderNumber) || purchaseOrderNumber.Length > 64
            || supplierId == Guid.Empty || matchedByUserId == Guid.Empty)
            throw new DomainException("La orden, el proveedor y el usuario que registra la factura son obligatorios.");
        if (string.IsNullOrWhiteSpace(supplierName) || supplierName.Trim().Length > 160)
            throw new DomainException("El proveedor de la factura no es válido.");
        if (string.IsNullOrWhiteSpace(invoiceNumber) || invoiceNumber.Trim().Length > 100)
            throw new DomainException("El número de factura del proveedor es obligatorio y no puede superar 100 caracteres.");
        if (dueDate is { } due && due < issuedOn) throw new DomainException("El vencimiento no puede ser anterior a la fecha de la factura.");
        if (reference?.Trim().Length > 160) throw new DomainException("La referencia no puede superar 160 caracteres.");
        var detail = lines?.ToArray() ?? throw new DomainException("Agrega líneas recibidas a la factura.");
        if (detail.Length is < 1 or > 200) throw new DomainException("La factura debe incluir entre 1 y 200 líneas.");
        if (detail.Any(x => x.TenantId != tenantId)) throw new DomainException("Las líneas de la factura deben pertenecer a la empresa activa.");
        if (detail.GroupBy(x => x.PurchaseOrderLineId).Any(x => x.Count() > 1)) throw new DomainException("Consolida cada línea de la orden en una sola línea facturada.");

        PurchaseOrderId = purchaseOrderId;
        PurchaseOrderNumber = purchaseOrderNumber.Trim();
        SupplierId = supplierId;
        SupplierName = supplierName.Trim();
        InvoiceNumber = invoiceNumber.Trim();
        IssuedOn = issuedOn;
        DueDate = dueDate;
        MatchedByUserId = matchedByUserId;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        _lines.AddRange(detail);
        Subtotal = decimal.Round(detail.Sum(x => x.LineTotal), 2, MidpointRounding.AwayFromZero);
        TaxAmount = decimal.Round(detail.Sum(x => x.TaxAmount), 2, MidpointRounding.AwayFromZero);
        Total = Subtotal + TaxAmount;
        if (Total <= 0m || Total > 999999999999.99m) throw new DomainException("El total de la factura debe ser mayor que cero y estar dentro del límite permitido.");
    }

    public Guid PurchaseOrderId { get; private set; }
    public string PurchaseOrderNumber { get; private set; } = string.Empty;
    public Guid SupplierId { get; private set; }
    public string SupplierName { get; private set; } = string.Empty;
    public string InvoiceNumber { get; private set; } = string.Empty;
    public DateOnly IssuedOn { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public Guid MatchedByUserId { get; private set; }
    public string? Reference { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<SupplierInvoiceLine> Lines => _lines;
    public IReadOnlyCollection<SupplierInvoiceAttachment> Attachments => _attachments;

    public SupplierInvoiceAttachment AddAttachment(Guid uploadedByUserId, string fileName, string contentType,
        byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length is 0 or > SupplierInvoiceAttachment.MaxFileBytes)
            throw new DomainException("El comprobante debe tener un tamaño máximo de 8 MB.");
        var hash = SupplierInvoiceAttachment.ComputeSha256(content);
        if (_attachments.Any(x => x.Sha256 == hash)) return _attachments.Single(x => x.Sha256 == hash);
        if (_attachments.Count >= 5) throw new DomainException("Cada factura admite hasta cinco comprobantes adjuntos.");
        var attachment = new SupplierInvoiceAttachment(TenantId, Id, uploadedByUserId, fileName, contentType, content);
        _attachments.Add(attachment);
        MarkUpdated();
        return attachment;
    }
}

public sealed class SupplierInvoiceLine : TenantEntity
{
    private SupplierInvoiceLine() { }

    public SupplierInvoiceLine(Guid tenantId, Guid purchaseOrderLineId, Guid productId, string sku,
        string productName, int quantity, decimal unitCost, decimal taxRate, decimal? taxAmountSnapshot = null) : base(tenantId)
    {
        if (purchaseOrderLineId == Guid.Empty || productId == Guid.Empty || string.IsNullOrWhiteSpace(sku) || sku.Trim().Length > 40)
            throw new DomainException("La línea facturada no corresponde a un producto válido de la orden.");
        if (string.IsNullOrWhiteSpace(productName) || productName.Trim().Length > 160)
            throw new DomainException("El nombre del producto facturado no es válido.");
        if (quantity is < 1 or > 100000) throw new DomainException("La cantidad facturada debe estar entre 1 y 100,000.");
        if (unitCost is < 0 or > 9999999999.99m || unitCost != decimal.Round(unitCost, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El costo facturado debe tener hasta dos decimales.");
        if (taxRate is < 0 or > 1 || taxRate != decimal.Round(taxRate, 4, MidpointRounding.AwayFromZero))
            throw new DomainException("La tasa de impuesto facturada no es válida.");
        if (taxAmountSnapshot is { } taxAmount
            && (taxAmount < 0 || taxAmount != decimal.Round(taxAmount, 2, MidpointRounding.AwayFromZero)))
            throw new DomainException("El impuesto facturado debe tener hasta dos decimales y no puede ser negativo.");
        PurchaseOrderLineId = purchaseOrderLineId;
        ProductId = productId;
        Sku = sku.Trim();
        ProductName = productName.Trim();
        Quantity = quantity;
        UnitCost = unitCost;
        TaxRate = taxRate;
        LineTotal = decimal.Round(unitCost * quantity, 2, MidpointRounding.AwayFromZero);
        TaxAmount = taxAmountSnapshot ?? decimal.Round(LineTotal * taxRate, 2, MidpointRounding.AwayFromZero);
    }

    public Guid SupplierInvoiceId { get; private set; }
    public Guid PurchaseOrderLineId { get; private set; }
    public Guid ProductId { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public string ProductName { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal LineTotal { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal TaxAmount { get; private set; }
}
