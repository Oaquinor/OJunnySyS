using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;

namespace OJunnySyS.Domain.Purchasing;

public enum PurchaseStatus { Draft, PartiallyReceived, Received, Cancelled }

public sealed class PurchaseOrder : TenantEntity
{
    private readonly List<PurchaseOrderLine> _lines = [];
    private readonly List<SupplierPayment> _payments = [];
    private PurchaseOrder() { }

    public PurchaseOrder(Guid tenantId, string number, Supplier supplier, IEnumerable<PurchaseOrderLine> lines, string? reference = null, DateOnly? dueDate = null, Guid warehouseId = default, Guid? purchaseRequestId = null) : base(tenantId)
    {
        if (string.IsNullOrWhiteSpace(number)) throw new DomainException("El número de compra es obligatorio.");
        if (number.Length > 64 || (reference?.Trim().Length ?? 0) > 100) throw new DomainException("El número o referencia de compra supera el largo permitido.");
        if (supplier.TenantId != tenantId || !supplier.IsActive) throw new DomainException("El proveedor no existe o está inactivo.");
        if (warehouseId == Guid.Empty) throw new DomainException("El almacén de recepción es obligatorio.");
        _lines.AddRange(lines);
        foreach (var line in _lines) line.AssignTenant(tenantId);
        if (_lines.Count == 0) throw new DomainException("La compra debe incluir al menos un producto.");
        if (_lines.Count > 200) throw new DomainException("Una orden no puede incluir más de 200 productos distintos.");
        if (_lines.Select(x => (x.ProductId, x.TaxRate)).Distinct().Count() != _lines.Count) throw new DomainException("Consolida las líneas duplicadas del mismo producto y tasa de impuesto.");
        Number = number.Trim(); SupplierId = supplier.Id; SupplierName = supplier.Name;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        DueDate = dueDate;
        WarehouseId = warehouseId;
        PurchaseRequestId = purchaseRequestId;
        Status = PurchaseStatus.Draft;
        Subtotal = _lines.Sum(x => x.LineTotal);
        TaxAmount = _lines.Sum(x => x.TaxAmount);
        Total = Subtotal + TaxAmount;
        if (Total > 999999999999.99m) throw new DomainException("El total de la compra supera el máximo permitido.");
    }

    public string Number { get; private set; } = "";
    public Guid SupplierId { get; private set; }
    public string SupplierName { get; private set; } = "";
    public string? Reference { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid? PurchaseRequestId { get; private set; }
    public PurchaseStatus Status { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<PurchaseOrderLine> Lines => _lines;
    public IReadOnlyCollection<SupplierPayment> Payments => _payments;
    public decimal AmountPaid => decimal.Round(_payments.Sum(x => x.Amount), 2);
    public decimal ReceivedTotal => decimal.Round(_lines.Sum(x => x.ReceivedTotal), 2, MidpointRounding.AwayFromZero);
    public decimal BalanceDue => Status == PurchaseStatus.Cancelled ? 0m : decimal.Round(ReceivedTotal - AmountPaid, 2);

    public PurchaseOrderLine Receive(Guid lineId, decimal quantity)
    {
        if (Status is PurchaseStatus.Received or PurchaseStatus.Cancelled) throw new DomainException("Esta compra no admite más recepciones.");
        var line = _lines.SingleOrDefault(x => x.Id == lineId) ?? throw new DomainException("La línea no pertenece a esta compra.");
        line.Receive(quantity);
        Status = _lines.All(x => x.IsFullyReceived) ? PurchaseStatus.Received : PurchaseStatus.PartiallyReceived;
        MarkUpdated();
        return line;
    }

    public void Cancel()
    {
        if (Status != PurchaseStatus.Draft || _payments.Count != 0) throw new DomainException("Solo se pueden cancelar compras sin recepciones ni pagos.");
        Status = PurchaseStatus.Cancelled; MarkUpdated();
    }

    public void RecordPayment(SupplierPayment payment)
    {
        if (Status == PurchaseStatus.Cancelled) throw new DomainException("No se puede pagar una compra cancelada.");
        if (payment.TenantId != TenantId || payment.PurchaseOrderId != Id) throw new DomainException("El pago no pertenece a esta compra.");
        if (payment.Amount > BalanceDue) throw new DomainException("El pago supera el saldo pendiente de la compra.");
        if (_payments.Any(x => x.IdempotencyKey == payment.IdempotencyKey)) throw new DomainException("Este pago ya fue registrado.");
        _payments.Add(payment);
        MarkUpdated();
    }
}

public enum SupplierPaymentMethod { Cash, BankTransfer, Card, Check, Other }

public sealed class SupplierPayment : TenantEntity
{
    private SupplierPayment() { }

    public SupplierPayment(Guid tenantId, Guid purchaseOrderId, Guid paidByUserId, Guid idempotencyKey,
        decimal amount, SupplierPaymentMethod method, string? reference, Guid? cashSessionId, Guid ledgerAccountId,
        string registerCode = "MAIN", Guid? supplierInvoiceId = null) : base(tenantId)
    {
        if (purchaseOrderId == Guid.Empty || paidByUserId == Guid.Empty || idempotencyKey == Guid.Empty)
            throw new DomainException("La compra, el usuario y la clave del pago son obligatorios.");
        if (supplierInvoiceId == Guid.Empty) throw new DomainException("La factura del proveedor no es válida.");
        if (amount is <= 0 or > 999999999999.99m) throw new DomainException("El abono debe ser mayor que cero y estar dentro del límite permitido.");
        if (ledgerAccountId == Guid.Empty) throw new DomainException("La cuenta de pago al proveedor es obligatoria.");
        if (!Enum.IsDefined(method)) throw new DomainException("El método de pago al proveedor no es válido.");
        if (method == SupplierPaymentMethod.Cash && cashSessionId is null) throw new DomainException("Un pago en efectivo debe quedar asociado a un turno de caja abierto.");
        if (method != SupplierPaymentMethod.Cash && cashSessionId is not null) throw new DomainException("Solo los pagos en efectivo se asocian a la caja.");
        if (reference?.Trim().Length > 100) throw new DomainException("La referencia no puede exceder 100 caracteres.");
        RegisterCode = OJunnySyS.Domain.Pos.PosRegister.NormalizeCode(registerCode);
        PurchaseOrderId = purchaseOrderId;
        PaidByUserId = paidByUserId;
        IdempotencyKey = idempotencyKey;
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        Method = method;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        CashSessionId = cashSessionId;
        LedgerAccountId = ledgerAccountId;
        SupplierInvoiceId = supplierInvoiceId;
    }

    public Guid PurchaseOrderId { get; private set; }
    public Guid? SupplierInvoiceId { get; private set; }
    public Guid PaidByUserId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public decimal Amount { get; private set; }
    public SupplierPaymentMethod Method { get; private set; }
    public string? Reference { get; private set; }
    public Guid? CashSessionId { get; private set; }
    public Guid LedgerAccountId { get; private set; }
    public string RegisterCode { get; private set; } = "MAIN";
}

public sealed class PurchaseOrderLine
{
    private PurchaseOrderLine() { }
    public PurchaseOrderLine(Guid productId, string sku, string productName, int quantity, decimal unitCost, decimal taxRate = 0m)
    {
        if (productId == Guid.Empty) throw new DomainException("El producto de la compra es obligatorio.");
        if (string.IsNullOrWhiteSpace(sku) || sku.Length > 40 || string.IsNullOrWhiteSpace(productName) || productName.Length > 160) throw new DomainException("Los datos del producto de la compra no son válidos.");
        if (quantity <= 0) throw new DomainException("La cantidad comprada debe ser mayor que cero.");
        if (unitCost is < 0 or > 9999999999.99m) throw new DomainException("El costo unitario debe estar entre 0 y 9,999,999,999.99.");
        if (taxRate is < 0 or > 1) throw new DomainException("La tasa de impuesto del artículo debe estar entre 0 y 100 por ciento.");
        ProductId = productId; Sku = sku; ProductName = productName;
        Quantity = quantity; UnitCost = decimal.Round(unitCost, 2); TaxRate = taxRate;
        LineTotal = decimal.Round(UnitCost * quantity, 2);
        if (LineTotal > 999999999999.99m) throw new DomainException("El importe de la línea supera el máximo permitido.");
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid TenantId { get; private set; }
    public Guid PurchaseOrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public string Sku { get; private set; } = "";
    public string ProductName { get; private set; } = "";
    public int Quantity { get; private set; }
    public decimal ReceivedQuantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal LineTotal { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal TaxAmount => decimal.Round(LineTotal * TaxRate, 2, MidpointRounding.AwayFromZero);
    public decimal ReceivedSubtotal => decimal.Round(UnitCost * ReceivedQuantity, 2, MidpointRounding.AwayFromZero);
    public decimal ReceivedTaxAmount => decimal.Round(ReceivedSubtotal * TaxRate, 2, MidpointRounding.AwayFromZero);
    public decimal ReceivedTotal => ReceivedSubtotal + ReceivedTaxAmount;
    public bool IsFullyReceived => ReceivedQuantity == Quantity;

    internal void Receive(decimal quantity)
    {
        InventoryQuantity.Validate(quantity);
        if (quantity <= 0) throw new DomainException("La cantidad recibida debe ser mayor que cero.");
        if (quantity > Quantity - ReceivedQuantity) throw new DomainException("La cantidad recibida supera lo ordenado.");
        ReceivedQuantity += quantity;
    }

    internal void AssignTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty || (TenantId != Guid.Empty && TenantId != tenantId))
            throw new DomainException("La línea de compra no pertenece a la empresa indicada.");
        TenantId = tenantId;
    }
}

public enum InventoryMovementType { PurchaseReceipt, Sale, SaleReturn, StockAdjustment, TransferOut, TransferIn, SupplierReturn, ManufacturingIssue, ManufacturingReceipt }

public sealed class InventoryMovement : TenantEntity
{
    private InventoryMovement() { }
    public InventoryMovement(Guid tenantId, Guid productId, InventoryMovementType type, decimal quantityDelta, decimal balanceAfter, string reference, Guid warehouseId = default, decimal? unitCostSnapshot = null, decimal? costedQuantitySnapshot = null, decimal? valuationAmountSnapshot = null, Guid? sourceDocumentId = null) : base(tenantId)
    {
        InventoryQuantity.Validate(balanceAfter);
        InventoryQuantity.Validate(quantityDelta);
        if (productId == Guid.Empty || warehouseId == Guid.Empty || quantityDelta == 0 || balanceAfter < 0) throw new DomainException("El movimiento de inventario no es válido.");
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 100) throw new DomainException("La referencia del movimiento no es válida.");
        ProductId = productId; WarehouseId = warehouseId; Type = type; QuantityDelta = quantityDelta; BalanceAfter = balanceAfter; Reference = reference;
        if (unitCostSnapshot is not null || costedQuantitySnapshot is not null || valuationAmountSnapshot is not null)
        {
            if (unitCostSnapshot is not { } cost || costedQuantitySnapshot is not { } quantity || valuationAmountSnapshot is not { } amount)
                throw new DomainException("La evidencia de valoración debe registrarse completa.");
            InventoryQuantity.Validate(quantity);
            if (cost < 0 || cost > 9999999999.9999m || cost != decimal.Round(cost, 4) || quantity < 0 || quantity > Math.Abs(quantityDelta) ||
                amount < 0 || amount > 999999999999.99m || amount != decimal.Round(amount, 2) || (quantity == 0 && amount != 0) ||
                (cost == 0 && amount != 0)) throw new DomainException("La evidencia de valoración no es válida.");
            UnitCostSnapshot = cost; CostedQuantitySnapshot = quantity; ValuationAmountSnapshot = amount;
        }
        if (sourceDocumentId == Guid.Empty) throw new DomainException("El documento de origen no es válido.");
        SourceDocumentId = sourceDocumentId;
    }
    public decimal? UnitCostSnapshot { get; private set; }
    public decimal? CostedQuantitySnapshot { get; private set; }
    public decimal? ValuationAmountSnapshot { get; private set; }
    public Guid? SourceDocumentId { get; private set; }
    public void LinkSourceDocument(Guid documentId)
    {
        if (documentId == Guid.Empty || SourceDocumentId is not null) throw new DomainException("El documento de origen ya está fijado o no es válido.");
        SourceDocumentId = documentId;
    }
    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public InventoryMovementType Type { get; private set; }
    public decimal QuantityDelta { get; private set; }
    public decimal BalanceAfter { get; private set; }
    public string Reference { get; private set; } = "";
}
