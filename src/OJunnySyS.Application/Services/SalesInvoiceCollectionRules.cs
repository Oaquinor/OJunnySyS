using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Application.Services;

public static class SalesInvoiceCollectionRules
{
    public static IReadOnlyList<CustomerReceiptRequest> Validate(CustomerReceiptRequest? single,
        IReadOnlyList<CustomerReceiptRequest>? batch, string registerCode, decimal? invoiceTotal = null)
    {
        if (single is not null && batch is not null)
            throw new DomainException("Usa un cobro inicial o un conjunto de cobros, no ambos.");
        var receipts = batch?.ToArray() ?? (single is not null ? [single] : Array.Empty<CustomerReceiptRequest>());
        if (batch is not null && (receipts.Length is < 1 or > 10))
            throw new DomainException("Selecciona entre uno y diez medios para el cobro inicial.");
        if (receipts.Any(x => x is null || x.IdempotencyKey == Guid.Empty || x.PaymentMethodId == Guid.Empty ||
                x.Amount <= 0m || x.Amount != decimal.Round(x.Amount, 2)))
            throw new DomainException("Cada cobro requiere clave, medio e importe positivo con hasta dos decimales.");
        if (receipts.Select(x => x.IdempotencyKey).Distinct().Count() != receipts.Length ||
            receipts.Select(x => x.PaymentMethodId).Distinct().Count() != receipts.Length)
            throw new DomainException("Cada medio de cobro y su clave deben aparecer una sola vez.");
        var register = PosRegister.NormalizeCode(registerCode);
        if (receipts.Any(x => PosRegister.NormalizeCode(x.RegisterCode) != register))
            throw new DomainException("Todos los cobros deben usar el mismo punto de facturación.");
        decimal total;
        try { total = receipts.Sum(x => x.Amount); }
        catch (OverflowException) { throw new DomainException("El importe del cobro supera el límite permitido."); }
        if (invoiceTotal is { } maximum && total > maximum)
            throw new DomainException("El cobro total no puede superar el importe de la factura.");
        return receipts;
    }
}
