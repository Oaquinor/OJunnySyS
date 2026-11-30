using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Pos;

/// <summary>Optional bank-account override for a payment method on a POS register.</summary>
public sealed class PosRegisterPaymentDestination : TenantEntity
{
    private PosRegisterPaymentDestination() { }

    public PosRegisterPaymentDestination(Guid tenantId, Guid registerId, Guid paymentMethodId, Guid bankAccountId) : base(tenantId)
    {
        if (registerId == Guid.Empty || paymentMethodId == Guid.Empty || bankAccountId == Guid.Empty)
            throw new DomainException("El destino bancario del medio de pago no es válido.");
        RegisterId = registerId;
        PaymentMethodId = paymentMethodId;
        BankAccountId = bankAccountId;
    }

    public Guid RegisterId { get; private set; }
    public Guid PaymentMethodId { get; private set; }
    public Guid BankAccountId { get; private set; }
}
