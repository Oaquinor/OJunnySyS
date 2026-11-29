using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Domain.Purchasing;

/// <summary>Cash or bank funds paid to a supplier before applying them to invoices.</summary>
public sealed class SupplierAdvance : TenantEntity
{
    private SupplierAdvance() { }

    public SupplierAdvance(Guid tenantId, Guid supplierId, string supplierName, string number, Guid paidByUserId,
        Guid idempotencyKey, decimal amount, SupplierPaymentMethod method, string? reference, Guid? cashSessionId,
        Guid ledgerAccountId, string registerCode, DateOnly issuedOn) : base(tenantId)
    {
        if (supplierId == Guid.Empty || paidByUserId == Guid.Empty || idempotencyKey == Guid.Empty || ledgerAccountId == Guid.Empty)
            throw new DomainException("El proveedor, el usuario, la clave de idempotencia y la cuenta de pago son obligatorios.");
        if (string.IsNullOrWhiteSpace(supplierName) || supplierName.Trim().Length > 160)
            throw new DomainException("El nombre del proveedor no es válido.");
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 40)
            throw new DomainException("La numeración del anticipo no es válida.");
        if (amount is <= 0 or > 999999999999.99m || amount != decimal.Round(amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El monto del anticipo debe ser positivo y tener hasta dos decimales.");
        if (!Enum.IsDefined(method)) throw new DomainException("El medio de pago del anticipo no es válido.");
        if (method == SupplierPaymentMethod.Cash && cashSessionId is null)
            throw new DomainException("Un anticipo en efectivo debe quedar asociado a un turno abierto.");
        if (method != SupplierPaymentMethod.Cash && cashSessionId is not null)
            throw new DomainException("Solo los anticipos en efectivo se asocian a un turno de caja.");
        if (reference?.Trim().Length > 100) throw new DomainException("La referencia no puede superar 100 caracteres.");

        SupplierId = supplierId;
        SupplierName = supplierName.Trim();
        Number = number.Trim();
        PaidByUserId = paidByUserId;
        IdempotencyKey = idempotencyKey;
        Amount = amount;
        Method = method;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        CashSessionId = cashSessionId;
        LedgerAccountId = ledgerAccountId;
        RegisterCode = PosRegister.NormalizeCode(registerCode);
        IssuedOn = issuedOn;
    }

    public Guid SupplierId { get; private set; }
    public string SupplierName { get; private set; } = string.Empty;
    public string Number { get; private set; } = string.Empty;
    public Guid PaidByUserId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public decimal Amount { get; private set; }
    public SupplierPaymentMethod Method { get; private set; }
    public string? Reference { get; private set; }
    public Guid? CashSessionId { get; private set; }
    public Guid LedgerAccountId { get; private set; }
    public string RegisterCode { get; private set; } = "MAIN";
    public DateOnly IssuedOn { get; private set; }
}

/// <summary>Applies part of a supplier advance to an open supplier invoice.</summary>
public sealed class SupplierAdvanceApplication : TenantEntity
{
    private SupplierAdvanceApplication() { }

    public SupplierAdvanceApplication(Guid tenantId, Guid supplierAdvanceId, Guid supplierInvoiceId, Guid supplierId,
        decimal amount, DateOnly appliedOn, Guid actorUserId, Guid idempotencyKey, string requestFingerprint) : base(tenantId)
    {
        if (supplierAdvanceId == Guid.Empty || supplierInvoiceId == Guid.Empty || supplierId == Guid.Empty
            || actorUserId == Guid.Empty || idempotencyKey == Guid.Empty)
            throw new DomainException("El anticipo, la factura, el proveedor, el usuario y la clave de aplicación son obligatorios.");
        if (amount is <= 0 or > 999999999999.99m || amount != decimal.Round(amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El monto aplicado debe ser positivo y tener hasta dos decimales.");
        if (string.IsNullOrWhiteSpace(requestFingerprint) || requestFingerprint.Length > 256)
            throw new DomainException("La solicitud de aplicación de anticipo no es válida.");

        SupplierAdvanceId = supplierAdvanceId;
        SupplierInvoiceId = supplierInvoiceId;
        SupplierId = supplierId;
        Amount = amount;
        AppliedOn = appliedOn;
        ActorUserId = actorUserId;
        IdempotencyKey = idempotencyKey;
        RequestFingerprint = requestFingerprint;
    }

    public Guid SupplierAdvanceId { get; private set; }
    public Guid SupplierInvoiceId { get; private set; }
    public Guid SupplierId { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly AppliedOn { get; private set; }
    public Guid ActorUserId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public string RequestFingerprint { get; private set; } = string.Empty;
}
