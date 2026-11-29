using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Purchasing;

/// <summary>Applies unused supplier credit to an open supplier invoice.</summary>
public sealed class SupplierCreditApplication : TenantEntity
{
    private SupplierCreditApplication() { }

    public SupplierCreditApplication(Guid tenantId, Guid supplierCreditNoteId, Guid supplierInvoiceId, Guid supplierId,
        decimal amount, DateOnly appliedOn, Guid actorUserId, Guid idempotencyKey, string requestFingerprint) : base(tenantId)
    {
        if (supplierCreditNoteId == Guid.Empty || supplierInvoiceId == Guid.Empty || supplierId == Guid.Empty
            || actorUserId == Guid.Empty || idempotencyKey == Guid.Empty)
            throw new DomainException("La nota, la factura, el proveedor, el usuario y la clave de aplicación son obligatorios.");
        if (amount <= 0m || amount > 999999999999.99m || amount != decimal.Round(amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El monto aplicado debe ser positivo y tener hasta dos decimales.");
        if (string.IsNullOrWhiteSpace(requestFingerprint) || requestFingerprint.Length > 256)
            throw new DomainException("La solicitud de aplicación de crédito no es válida.");

        SupplierCreditNoteId = supplierCreditNoteId;
        SupplierInvoiceId = supplierInvoiceId;
        SupplierId = supplierId;
        Amount = amount;
        AppliedOn = appliedOn;
        ActorUserId = actorUserId;
        IdempotencyKey = idempotencyKey;
        RequestFingerprint = requestFingerprint;
    }

    public Guid SupplierCreditNoteId { get; private set; }
    public Guid SupplierInvoiceId { get; private set; }
    public Guid SupplierId { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly AppliedOn { get; private set; }
    public Guid ActorUserId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public string RequestFingerprint { get; private set; } = string.Empty;
}
