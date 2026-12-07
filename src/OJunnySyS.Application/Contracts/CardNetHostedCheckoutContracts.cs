using System.Text.Json.Serialization;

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
