using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Domain.Accounting;

/// <summary>A paid, non-inventory operating expense with immutable accounting snapshots.</summary>
public sealed class Expense : TenantEntity
{
    private Expense() { }

    public Expense(Guid tenantId, string number, Guid idempotencyKey, Guid createdByUserId,
        DateOnly issuedOn, string description, Guid? supplierId, string? supplierName, string? supplierDocumentNumber,
        Guid? taxProfileId, decimal taxRate, decimal subtotal, ChartAccount expenseAccount,
        TenantPaymentMethod paymentMethod, ChartAccount paymentAccount, Guid? cashSessionId,
        string? registerCode, string? cashNumber,
        Guid? costCenterId = null, string? costCenterCode = null, string? costCenterName = null,
        Guid? approvalRequestId = null) : base(tenantId)
    {
        if (idempotencyKey == Guid.Empty || createdByUserId == Guid.Empty) throw new DomainException("La clave y el usuario del gasto son obligatorios.");
        if (issuedOn == default) throw new DomainException("La fecha del gasto es obligatoria.");
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 64) throw new DomainException("El número del gasto no es válido.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length is < 3 or > 240) throw new DomainException("La descripción del gasto debe tener entre 3 y 240 caracteres.");
        if ((supplierId is null) != (supplierName is null) || supplierId == Guid.Empty) throw new DomainException("El proveedor del gasto no está completo.");
        if (supplierId is null && !string.IsNullOrWhiteSpace(supplierDocumentNumber)) throw new DomainException("Asocia el comprobante a un proveedor.");
        if (supplierName?.Trim().Length > 160 || supplierDocumentNumber?.Trim().Length > 100) throw new DomainException("Los datos del comprobante del proveedor son demasiado largos.");
        if (taxProfileId == Guid.Empty || taxRate is < 0m or > 1m) throw new DomainException("El perfil o porcentaje de impuesto no es válido.");
        if (subtotal is <= 0m or > 999999999999.99m || subtotal != decimal.Round(subtotal, 2, MidpointRounding.AwayFromZero)) throw new DomainException("El subtotal debe ser positivo y tener hasta dos decimales.");
        if (expenseAccount.TenantId != tenantId || expenseAccount.Type != AccountType.Expense || !expenseAccount.IsActive) throw new DomainException("Selecciona una cuenta de gasto activa de esta empresa.");
        if (paymentAccount.TenantId != tenantId || paymentAccount.Type != AccountType.Asset || !paymentAccount.Code.StartsWith("10", StringComparison.Ordinal) || !paymentAccount.IsActive)
            throw new DomainException("El medio de pago debe usar una cuenta activa de efectivo o banco.");
        if (paymentMethod.TenantId != tenantId || !paymentMethod.IsActive || paymentMethod.LedgerAccountId != paymentAccount.Id)
            throw new DomainException("El medio de pago no coincide con la cuenta contable activa.");
        if ((paymentMethod.Type == PaymentMethodType.Cash) != (cashSessionId is not null) ||
            (cashSessionId is null) != (registerCode is null) || (cashSessionId is null) != (cashNumber is null))
            throw new DomainException("El efectivo requiere una caja abierta y su número de gasto; otros medios no se asocian al turno de caja.");
        if (registerCode?.Trim().Length is < 1 or > 40 || cashNumber?.Trim().Length > 64) throw new DomainException("La numeración del gasto de caja no es válida.");
        if ((costCenterId is null) != (costCenterCode is null) || (costCenterId is null) != (costCenterName is null) || costCenterId == Guid.Empty)
            throw new DomainException("El centro de costo del gasto no está completo.");
        if (approvalRequestId == Guid.Empty) throw new DomainException("La solicitud de aprobación no es válida.");
        if (costCenterCode?.Trim().Length is < 2 or > 24 || costCenterName?.Trim().Length is < 2 or > 120)
            throw new DomainException("El centro de costo del gasto no es válido.");

        IdempotencyKey = idempotencyKey;
        Number = number.Trim();
        CreatedByUserId = createdByUserId;
        IssuedOn = issuedOn;
        Description = description.Trim();
        SupplierId = supplierId;
        SupplierName = supplierName?.Trim();
        SupplierDocumentNumber = string.IsNullOrWhiteSpace(supplierDocumentNumber) ? null : supplierDocumentNumber.Trim();
        TaxProfileId = taxProfileId;
        TaxRate = taxRate;
        Subtotal = subtotal;
        TaxAmount = decimal.Round(subtotal * taxRate, 2, MidpointRounding.AwayFromZero);
        Total = Subtotal + TaxAmount;
        if (Total > 999999999999.99m) throw new DomainException("El total del gasto supera el límite permitido.");
        ExpenseAccountId = expenseAccount.Id; ExpenseAccountCode = expenseAccount.Code; ExpenseAccountName = expenseAccount.Name;
        PaymentMethodId = paymentMethod.Id; PaymentMethodName = paymentMethod.Name; PaymentMethodType = paymentMethod.Type;
        PaymentAccountId = paymentAccount.Id; PaymentAccountCode = paymentAccount.Code; PaymentAccountName = paymentAccount.Name;
        CashSessionId = cashSessionId;
        RegisterCode = registerCode?.Trim().ToUpperInvariant();
        CashNumber = cashNumber?.Trim();
        CostCenterId = costCenterId; CostCenterCode = costCenterCode?.Trim(); CostCenterName = costCenterName?.Trim();
        ApprovalRequestId = approvalRequestId;
    }

    public Guid IdempotencyKey { get; private set; }
    public string Number { get; private set; } = string.Empty;
    public Guid CreatedByUserId { get; private set; }
    public DateOnly IssuedOn { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public Guid? SupplierId { get; private set; }
    public string? SupplierName { get; private set; }
    public string? SupplierDocumentNumber { get; private set; }
    public Guid? TaxProfileId { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public Guid ExpenseAccountId { get; private set; }
    public string ExpenseAccountCode { get; private set; } = string.Empty;
    public string ExpenseAccountName { get; private set; } = string.Empty;
    public Guid PaymentMethodId { get; private set; }
    public string PaymentMethodName { get; private set; } = string.Empty;
    public PaymentMethodType PaymentMethodType { get; private set; }
    public Guid PaymentAccountId { get; private set; }
    public string PaymentAccountCode { get; private set; } = string.Empty;
    public string PaymentAccountName { get; private set; } = string.Empty;
    public Guid? CashSessionId { get; private set; }
    public string? RegisterCode { get; private set; }
    public string? CashNumber { get; private set; }
    public Guid? CostCenterId { get; private set; }
    public string? CostCenterCode { get; private set; }
    public string? CostCenterName { get; private set; }
    public Guid? ApprovalRequestId { get; private set; }
}
