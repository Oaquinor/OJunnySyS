using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Purchasing;

/// <summary>A supplier credit memo that returns previously invoiced goods to the supplier.</summary>
public sealed class SupplierCreditNote : TenantEntity
{
    private readonly List<SupplierCreditNoteLine> _lines = [];
    private SupplierCreditNote() { }

    public SupplierCreditNote(Guid tenantId, Guid supplierInvoiceId, Guid purchaseOrderId, string purchaseOrderNumber,
        Guid supplierId, string supplierName, string invoiceNumber, string creditNoteNumber, DateOnly issuedOn,
        Guid actorUserId, Guid idempotencyKey, string requestFingerprint, string? reference, decimal appliedToInvoiceAmount,
        decimal unappliedAmount, IEnumerable<SupplierCreditNoteLine> lines) : base(tenantId)
    {
        if (supplierInvoiceId == Guid.Empty || purchaseOrderId == Guid.Empty || supplierId == Guid.Empty || actorUserId == Guid.Empty || idempotencyKey == Guid.Empty)
            throw new DomainException("La factura, orden, proveedor, usuario y clave de idempotencia son obligatorios.");
        if (string.IsNullOrWhiteSpace(purchaseOrderNumber) || purchaseOrderNumber.Length > 64 || string.IsNullOrWhiteSpace(supplierName) || supplierName.Length > 160)
            throw new DomainException("Los datos de proveedor u orden no son válidos.");
        if (string.IsNullOrWhiteSpace(invoiceNumber) || invoiceNumber.Length > 100 || string.IsNullOrWhiteSpace(creditNoteNumber) || creditNoteNumber.Trim().Length > 100)
            throw new DomainException("Indica la factura y el número de nota de crédito del proveedor.");
        if (requestFingerprint is null || requestFingerprint.Length is < 1 or > 12000) throw new DomainException("La solicitud de nota de crédito no es válida.");
        if (reference?.Trim().Length > 160) throw new DomainException("La referencia no puede superar 160 caracteres.");
        var detail = lines?.ToArray() ?? throw new DomainException("Agrega los productos devueltos.");
        if (detail.Length is < 1 or > 200 || detail.Any(x => x.TenantId != tenantId || x.SupplierInvoiceId != supplierInvoiceId))
            throw new DomainException("La nota debe incluir entre 1 y 200 líneas de la misma factura y empresa.");
        if (detail.GroupBy(x => x.SupplierInvoiceLineId).Any(x => x.Count() > 1))
            throw new DomainException("Consolida cada línea de factura en una sola línea devuelta.");

        SupplierInvoiceId = supplierInvoiceId; PurchaseOrderId = purchaseOrderId; PurchaseOrderNumber = purchaseOrderNumber.Trim();
        SupplierId = supplierId; SupplierName = supplierName.Trim(); InvoiceNumber = invoiceNumber.Trim();
        CreditNoteNumber = creditNoteNumber.Trim(); IssuedOn = issuedOn; ActorUserId = actorUserId;
        IdempotencyKey = idempotencyKey; RequestFingerprint = requestFingerprint; Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        _lines.AddRange(detail);
        Subtotal = decimal.Round(detail.Sum(x => x.LineTotal), 2, MidpointRounding.AwayFromZero);
        TaxAmount = decimal.Round(detail.Sum(x => x.TaxAmount), 2, MidpointRounding.AwayFromZero);
        Total = Subtotal + TaxAmount;
        if (Total <= 0m || Total > 999999999999.99m) throw new DomainException("El total de la nota debe ser positivo y estar dentro del límite permitido.");
        if (appliedToInvoiceAmount < 0m || unappliedAmount < 0m
            || appliedToInvoiceAmount + unappliedAmount != Total)
            throw new DomainException("La aplicación inicial y el saldo a favor deben coincidir con el total de la nota.");
        AppliedToInvoiceAmount = appliedToInvoiceAmount;
        UnappliedAmount = unappliedAmount;
    }

    public Guid SupplierInvoiceId { get; private set; }
    public Guid PurchaseOrderId { get; private set; }
    public string PurchaseOrderNumber { get; private set; } = string.Empty;
    public Guid SupplierId { get; private set; }
    public string SupplierName { get; private set; } = string.Empty;
    public string InvoiceNumber { get; private set; } = string.Empty;
    public string CreditNoteNumber { get; private set; } = string.Empty;
    public DateOnly IssuedOn { get; private set; }
    public Guid ActorUserId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public string RequestFingerprint { get; private set; } = string.Empty;
    public string? Reference { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public decimal AppliedToInvoiceAmount { get; private set; }
    public decimal UnappliedAmount { get; private set; }
    public IReadOnlyCollection<SupplierCreditNoteLine> Lines => _lines;
}

public sealed class SupplierCreditNoteLine : TenantEntity
{
    private SupplierCreditNoteLine() { }

    public SupplierCreditNoteLine(Guid tenantId, Guid supplierInvoiceId, Guid supplierInvoiceLineId, Guid purchaseOrderLineId,
        Guid productId, string sku, string productName, int quantity, decimal unitCost, decimal taxRate, decimal taxAmount) : base(tenantId)
    {
        if (supplierInvoiceId == Guid.Empty || supplierInvoiceLineId == Guid.Empty || purchaseOrderLineId == Guid.Empty || productId == Guid.Empty)
            throw new DomainException("La línea devuelta debe estar asociada a una línea de factura válida.");
        if (string.IsNullOrWhiteSpace(sku) || sku.Trim().Length > 40 || string.IsNullOrWhiteSpace(productName) || productName.Trim().Length > 160)
            throw new DomainException("Los datos del producto devuelto no son válidos.");
        if (quantity is < 1 or > 100000) throw new DomainException("La cantidad devuelta debe estar entre 1 y 100,000.");
        if (unitCost is < 0 or > 9999999999.99m || unitCost != decimal.Round(unitCost, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El costo de la línea devuelta no es válido.");
        if (taxRate is < 0 or > 1 || taxRate != decimal.Round(taxRate, 4, MidpointRounding.AwayFromZero))
            throw new DomainException("La tasa de impuesto de la línea no es válida.");
        if (taxAmount < 0 || taxAmount != decimal.Round(taxAmount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El impuesto de la línea devuelta no es válido.");
        SupplierInvoiceId = supplierInvoiceId; SupplierInvoiceLineId = supplierInvoiceLineId; PurchaseOrderLineId = purchaseOrderLineId;
        ProductId = productId; Sku = sku.Trim(); ProductName = productName.Trim(); Quantity = quantity; UnitCost = unitCost;
        TaxRate = taxRate; LineTotal = decimal.Round(unitCost * quantity, 2, MidpointRounding.AwayFromZero); TaxAmount = taxAmount;
    }

    public Guid SupplierCreditNoteId { get; private set; }
    public Guid SupplierInvoiceId { get; private set; }
    public Guid SupplierInvoiceLineId { get; private set; }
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
