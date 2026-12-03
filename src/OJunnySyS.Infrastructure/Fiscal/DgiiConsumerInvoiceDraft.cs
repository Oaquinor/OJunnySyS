using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Infrastructure.Fiscal;

/// <summary>Validated sale snapshot consumed by the DGII ECF32 serializer.</summary>
public sealed record DgiiConsumerInvoiceDraft(
    string IssuerRnc,
    string IssuerLegalName,
    string IssuerAddress,
    string? IssuerPhone,
    string? IssuerEmail,
    string? BuyerRnc,
    string? BuyerName,
    string? BuyerEmail,
    string? BuyerAddress,
    string ENcf,
    DateTimeOffset IssuedAt,
    DateTimeOffset SignatureAt,
    string IncomeType,
    string PaymentType,
    IReadOnlyList<DgiiInvoicePayment> Payments,
    IReadOnlyList<DgiiInvoiceLine> Lines);

public sealed record DgiiInvoicePayment(string Form, decimal Amount);

public sealed record DgiiInvoiceLine(
    string Sku,
    string Name,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal TaxAmount,
    DgiiTaxIndicator? TaxIndicator,
    decimal TaxRate);
