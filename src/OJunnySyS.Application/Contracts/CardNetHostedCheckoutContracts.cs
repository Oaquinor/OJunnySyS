using System.Text.Json.Serialization;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Application.Contracts;

public sealed record CardNetHostedSessionRequest(
    long AmountMinorUnits,
    long TaxMinorUnits,
    string CurrencyCode,
    string OrderId,
    string TransactionId,
    Uri ReturnUrl,
    Uri CancelUrl);

public sealed record CardNetHostedSession(string SessionId, string SessionKey);

public sealed record CardNetHostedTransactionResult(
    [property: JsonPropertyName("OrdenID")]
    string? OrderId,
    [property: JsonPropertyName("TransactionID")]
    string? TransactionId,
    [property: JsonPropertyName("ResponseCode")]
    string? ResponseCode,
    [property: JsonPropertyName("RemoteResponseCode")]
    string? RemoteResponseCode,
    [property: JsonPropertyName("AuthorizationCode")]
    string? AuthorizationCode,
    [property: JsonPropertyName("RetrievalReferenceNumber")]
    string? RetrievalReferenceNumber);

public sealed record CardNetInvoiceForCheckout(Guid InvoiceId, string InvoiceNumber, decimal Amount,
    string CurrencyCode, SubscriptionInvoiceStatus Status);

public sealed record CardNetPendingCheckout(Guid PaymentId, Guid InvoiceId, string SessionId,
    string? ProtectedSessionKey, string OrderId, string TransactionId, decimal Amount, string CurrencyCode,
    SubscriptionPaymentStatus Status, DateTimeOffset StartedAtUtc, SubscriptionPaymentSummary PaymentSummary);

public sealed record CardNetCheckoutLaunch(Uri AuthorizationUri, string SessionId, string InvoiceNumber,
    decimal Amount, string CurrencyCode);

public sealed record StartCardNetCheckoutRequest(Guid InvoiceId, Uri ReturnUrl, Uri CancelUrl);
