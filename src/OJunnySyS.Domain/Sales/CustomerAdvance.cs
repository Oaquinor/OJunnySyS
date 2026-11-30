using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Domain.Sales;

/// <summary>Customer funds collected before they are applied to an open credit sale.</summary>
public sealed class CustomerAdvance : TenantEntity
{
    private CustomerAdvance() { }

    public CustomerAdvance(Guid tenantId, Guid customerId, string customerName, string number, Guid receivedByUserId,
        Guid idempotencyKey, Guid paymentMethodId, string methodName, PaymentMethodType methodType, decimal amount,
        string? reference, Guid ledgerAccountId, Guid? cashSessionId, string registerCode, DateOnly issuedOn) : base(tenantId)
    {
        if (customerId == Guid.Empty || receivedByUserId == Guid.Empty || idempotencyKey == Guid.Empty
            || paymentMethodId == Guid.Empty || ledgerAccountId == Guid.Empty)
            throw new DomainException("El cliente, usuario, clave, medio de pago y cuenta contable son obligatorios.");
        if (string.IsNullOrWhiteSpace(customerName) || customerName.Trim().Length > 160)
            throw new DomainException("El nombre del cliente no es válido.");
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 40)
            throw new DomainException("La numeración del anticipo no es válida.");
        if (string.IsNullOrWhiteSpace(methodName) || methodName.Trim().Length > 80 || !Enum.IsDefined(methodType))
            throw new DomainException("El medio de cobro no es válido.");
        if (amount is <= 0m or > 999999999999.99m || amount != decimal.Round(amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El monto debe ser positivo y tener hasta dos decimales.");
        if (methodType == PaymentMethodType.Cash && cashSessionId is null)
            throw new DomainException("El efectivo debe asociarse a un turno de caja abierto.");
        if (methodType != PaymentMethodType.Cash && cashSessionId is not null)
            throw new DomainException("Solo los cobros en efectivo se asocian a un turno de caja.");
        if (reference?.Trim().Length > 120) throw new DomainException("La referencia no puede superar 120 caracteres.");

        CustomerId = customerId; CustomerName = customerName.Trim(); Number = number.Trim(); ReceivedByUserId = receivedByUserId;
        IdempotencyKey = idempotencyKey; PaymentMethodId = paymentMethodId; MethodName = methodName.Trim();
        MethodType = methodType; Amount = amount; Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        LedgerAccountId = ledgerAccountId; CashSessionId = cashSessionId; RegisterCode = PosRegister.NormalizeCode(registerCode); IssuedOn = issuedOn;
    }

    public Guid CustomerId { get; private set; }
    public string CustomerName { get; private set; } = string.Empty;
    public string Number { get; private set; } = string.Empty;
    public Guid ReceivedByUserId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public Guid PaymentMethodId { get; private set; }
    public string MethodName { get; private set; } = string.Empty;
    public PaymentMethodType MethodType { get; private set; }
    public decimal Amount { get; private set; }
    public string? Reference { get; private set; }
    public Guid LedgerAccountId { get; private set; }
    public Guid? CashSessionId { get; private set; }
    public string RegisterCode { get; private set; } = "MAIN";
    public DateOnly IssuedOn { get; private set; }
}

/// <summary>Applies a customer advance to one open credit sale.</summary>
public sealed class CustomerAdvanceApplication : TenantEntity
{
    private CustomerAdvanceApplication() { }

    public CustomerAdvanceApplication(Guid tenantId, Guid customerAdvanceId, Guid saleId, Guid customerId, decimal amount,
        DateOnly appliedOn, Guid actorUserId, Guid idempotencyKey, string fingerprint) : base(tenantId)
    {
        if (customerAdvanceId == Guid.Empty || saleId == Guid.Empty || customerId == Guid.Empty
            || actorUserId == Guid.Empty || idempotencyKey == Guid.Empty)
            throw new DomainException("El anticipo, venta, cliente, usuario y clave de aplicación son obligatorios.");
        if (amount is <= 0m or > 999999999999.99m || amount != decimal.Round(amount, 2, MidpointRounding.AwayFromZero))
            throw new DomainException("El monto aplicado debe ser positivo y tener hasta dos decimales.");
        if (string.IsNullOrWhiteSpace(fingerprint) || fingerprint.Length > 256)
            throw new DomainException("La solicitud de aplicación no es válida.");
        CustomerAdvanceId = customerAdvanceId; SaleId = saleId; CustomerId = customerId; Amount = amount;
        AppliedOn = appliedOn; ActorUserId = actorUserId; IdempotencyKey = idempotencyKey; RequestFingerprint = fingerprint;
    }

    public Guid CustomerAdvanceId { get; private set; }
    public Guid SaleId { get; private set; }
    public Guid CustomerId { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly AppliedOn { get; private set; }
    public Guid ActorUserId { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public string RequestFingerprint { get; private set; } = string.Empty;
}
